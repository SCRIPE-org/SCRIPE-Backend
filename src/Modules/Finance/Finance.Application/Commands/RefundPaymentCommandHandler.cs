using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Finance.Application.Commands;

/// <summary>
/// Records an explicit Finance refund correction while enforcing line-level operational scope,
/// settlement conservation, and idempotent replay safety.
/// </summary>
public sealed partial class RefundPaymentCommandHandler
    : IRequestHandler<RefundPaymentCommand, Result<PaymentRefundResponse>>
{
    private const string Permission = "finance.refunds.approve";

    private readonly IRecordedPaymentRepository _payments;
    private readonly ICustomerInvoiceRepository _invoices;
    private readonly IPaymentAllocationRepository _allocations;
    private readonly IPaymentRefundRepository _refunds;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ILocalizer _l;
    private readonly ILogger<RefundPaymentCommandHandler> _logger;
    private readonly ICustomerInvoiceLineRepository? _invoiceLines;
    private readonly IPaymentAllocationLineRepository? _allocationLines;
    private readonly IPaymentRefundLineRepository? _refundLines;

    [ActivatorUtilitiesConstructor]
    public RefundPaymentCommandHandler(
        IRecordedPaymentRepository payments,
        ICustomerInvoiceRepository invoices,
        IPaymentAllocationRepository allocations,
        IPaymentRefundRepository refunds,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        FinanceOperationalScopeGuard scope,
        ILocalizer localizer,
        ILogger<RefundPaymentCommandHandler> logger,
        ICustomerInvoiceLineRepository? invoiceLines = null,
        IPaymentAllocationLineRepository? allocationLines = null,
        IPaymentRefundLineRepository? refundLines = null
    )
    {
        _payments = payments;
        _invoices = invoices;
        _allocations = allocations;
        _refunds = refunds;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _scope = scope;
        _l = localizer;
        _logger = logger;
        _invoiceLines = invoiceLines;
        _allocationLines = allocationLines;
        _refundLines = refundLines;
    }

    public RefundPaymentCommandHandler(
        IRecordedPaymentRepository payments,
        ICustomerInvoiceRepository invoices,
        IPaymentAllocationRepository allocations,
        IPaymentRefundRepository refunds,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        FinanceOperationalScopeGuard scope,
        ILocalizer localizer,
        ILogger<RefundPaymentCommandHandler> logger
    )
        : this(
            payments,
            invoices,
            allocations,
            refunds,
            unitOfWork,
            currentUser,
            ids,
            scope,
            localizer,
            logger,
            null,
            null,
            null
        ) { }

    public async Task<Result<PaymentRefundResponse>> Handle(
        RefundPaymentCommand request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, Permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!_currentUser.Id.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["finance.actorRequired"]);

        var paymentId = FinanceHandlerSupport.ResolveRequiredId(request.PaymentId, _ids, _l);
        if (!paymentId.IsSuccess)
            return paymentId.Error;
        var invoiceId = FinanceHandlerSupport.ResolveRequiredId(request.InvoiceId, _ids, _l);
        if (!invoiceId.IsSuccess)
            return invoiceId.Error;
        var idempotencyKey = FinanceHandlerSupport.NormalizeIdempotencyKey(
            request.IdempotencyKey,
            _l
        );
        if (!idempotencyKey.IsSuccess)
            return idempotencyKey.Error;
        if (request.Amount <= 0m)
            return Error.Validation(ErrorCodes.Range, _l["finance.refundAmountPositive"]);
        if (!FinanceHandlerSupport.FitsFinanceDecimalStorage(request.Amount))
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.amountPrecisionInvalid"]);
        if (
            string.IsNullOrWhiteSpace(request.Reason)
            || FinanceHandlerSupport.Exceeds(request.Reason, 500)
            || FinanceHandlerSupport.Exceeds(request.ExternalReference, 200)
        )
            return Error.Validation(ErrorCodes.Required, _l["finance.refundDetailsInvalid"]);

        IReadOnlyList<FinanceHandlerSupport.DecodedLineAttribution>? explicitLines = null;
        if (request.LineRefunds is { Count: > 0 })
        {
            var decoded = FinanceHandlerSupport.DecodeLineAttributions(
                request.LineRefunds,
                request.Amount,
                _ids,
                _l
            );
            if (!decoded.IsSuccess)
                return decoded.Error;
            explicitLines = decoded.Value;
        }

        var payment = await _payments.GetByIdAsync(paymentId.Value, ct);
        var invoice = await _invoices.GetByIdAsync(invoiceId.Value, ct);
        if (
            payment is null
            || invoice is null
            || payment.IsDeleted
            || invoice.IsDeleted
            || payment.TenantId != tenant.Value
            || invoice.TenantId != tenant.Value
        )
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);

        var paymentScope = await _scope.EnsureCanAccessPaymentAsync(tenant.Value, payment, ct);
        if (!paymentScope.IsSuccess)
            return paymentScope.Error;

        var linePlanResult = await FinanceLineSettlementHelper.PlanRefundsAsync(
            tenant.Value,
            payment,
            invoice,
            request.Amount,
            explicitLines,
            _invoiceLines,
            _allocations,
            _refunds,
            _allocationLines,
            _refundLines,
            _scope,
            _l,
            ct
        );
        if (!linePlanResult.IsSuccess)
            return linePlanResult.Error;

        var reason = request.Reason.Trim();
        var externalReference = FinanceHandlerSupport.NormalizeOptional(
            request.ExternalReference,
            200
        );
        var existing = await _refunds.GetByIdempotencyKeyAsync(idempotencyKey.Value, ct);
        if (existing is not null)
        {
            return await BuildReplayOrConflictAsync(
                existing,
                payment.Id,
                invoice.Id,
                request.Amount,
                reason,
                externalReference,
                explicitLines,
                "finance.refundIdempotencyConflict",
                ct
            );
        }

        if (payment.Status == PaymentStatus.Voided || invoice.Status == InvoiceStatus.Voided)
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["finance.voidedRecordCannotRefund"]
            );
        if (
            !string.Equals(
                payment.CurrencyCode,
                invoice.CurrencyCode,
                StringComparison.OrdinalIgnoreCase
            )
            || payment.PayerContactId != invoice.PayerContactId
            || (
                payment.ReservationId.HasValue
                && invoice.ReservationId.HasValue
                && payment.ReservationId != invoice.ReservationId
            )
            || (
                payment.FacilityResourceProfileId.HasValue
                && invoice.FacilityResourceProfileId.HasValue
                && payment.FacilityResourceProfileId != invoice.FacilityResourceProfileId
            )
        )
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["finance.refundRelationshipMismatch"]
            );

        var allocatedForPair = await _allocations.GetTotalByPaymentAndInvoiceAsync(
            payment.Id,
            invoice.Id,
            ct
        );
        var refundedForPair = await _refunds.GetTotalByPaymentAndInvoiceAsync(
            payment.Id,
            invoice.Id,
            ct
        );
        if (
            request.Amount > Math.Max(allocatedForPair - refundedForPair, 0m)
            || request.Amount > payment.AllocatedAmount
            || request.Amount > invoice.PaidAmount
        )
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["finance.refundExceedsCollectedAmount"]
            );

        return await CommitRefundAsync(
            tenant.Value,
            payment,
            invoice,
            request.Amount,
            idempotencyKey.Value,
            reason,
            externalReference,
            linePlanResult.Value,
            explicitLines,
            ct
        );
    }
}
