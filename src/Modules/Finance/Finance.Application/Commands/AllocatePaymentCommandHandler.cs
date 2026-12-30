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
/// Allocates unallocated balance from a <see cref="RecordedPayment"/> onto a
/// <see cref="CustomerInvoice"/> while enforcing line-level operational scope and optimistic
/// concurrency tokens.
/// </summary>
public sealed partial class AllocatePaymentCommandHandler
    : IRequestHandler<AllocatePaymentCommand, Result<PaymentAllocationResponse>>
{
    private const string Permission = "finance.payment-allocations.update";

    private readonly IRecordedPaymentRepository _payments;
    private readonly ICustomerInvoiceRepository _invoices;
    private readonly IPaymentAllocationRepository _allocations;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ILocalizer _l;
    private readonly ILogger<AllocatePaymentCommandHandler> _logger;
    private readonly ICustomerInvoiceLineRepository? _invoiceLines;
    private readonly IPaymentAllocationLineRepository? _allocationLines;

    [ActivatorUtilitiesConstructor]
    public AllocatePaymentCommandHandler(
        IRecordedPaymentRepository payments,
        ICustomerInvoiceRepository invoices,
        IPaymentAllocationRepository allocations,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        FinanceOperationalScopeGuard scope,
        ILocalizer localizer,
        ILogger<AllocatePaymentCommandHandler> logger,
        ICustomerInvoiceLineRepository? invoiceLines = null,
        IPaymentAllocationLineRepository? allocationLines = null
    )
    {
        _payments = payments;
        _invoices = invoices;
        _allocations = allocations;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _scope = scope;
        _l = localizer;
        _logger = logger;
        _invoiceLines = invoiceLines;
        _allocationLines = allocationLines;
    }

    public AllocatePaymentCommandHandler(
        IRecordedPaymentRepository payments,
        ICustomerInvoiceRepository invoices,
        IPaymentAllocationRepository allocations,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        FinanceOperationalScopeGuard scope,
        ILocalizer localizer,
        ILogger<AllocatePaymentCommandHandler> logger
    )
        : this(
            payments,
            invoices,
            allocations,
            unitOfWork,
            currentUser,
            ids,
            scope,
            localizer,
            logger,
            null,
            null
        ) { }

    public async Task<Result<PaymentAllocationResponse>> Handle(
        AllocatePaymentCommand request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, Permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;

        var idempotencyKey = FinanceHandlerSupport.NormalizeIdempotencyKey(
            request.IdempotencyKey,
            _l
        );
        if (!idempotencyKey.IsSuccess)
            return idempotencyKey.Error;
        if (request.Amount <= 0m)
            return Error.Validation(ErrorCodes.Range, _l["finance.allocationAmountPositive"]);
        if (!FinanceHandlerSupport.FitsFinanceDecimalStorage(request.Amount))
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.amountPrecisionInvalid"]);

        IReadOnlyList<FinanceHandlerSupport.DecodedLineAttribution>? explicitLines = null;
        if (request.LineAllocations is { Count: > 0 })
        {
            var decoded = FinanceHandlerSupport.DecodeLineAttributions(
                request.LineAllocations,
                request.Amount,
                _ids,
                _l
            );
            if (!decoded.IsSuccess)
                return decoded.Error;
            explicitLines = decoded.Value;
        }

        var paymentId = FinanceHandlerSupport.ResolveRequiredId(request.PaymentId, _ids, _l);
        if (!paymentId.IsSuccess)
            return paymentId.Error;
        var invoiceId = FinanceHandlerSupport.ResolveRequiredId(request.InvoiceId, _ids, _l);
        if (!invoiceId.IsSuccess)
            return invoiceId.Error;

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

        var linePlanResult = await FinanceLineSettlementHelper.PlanAllocationsAsync(
            tenant.Value,
            payment,
            invoice,
            request.Amount,
            explicitLines,
            _invoiceLines,
            _scope,
            _l,
            ct
        );
        if (!linePlanResult.IsSuccess)
            return linePlanResult.Error;

        var existing = await _allocations.GetByIdempotencyKeyAsync(idempotencyKey.Value, ct);
        if (existing is not null)
        {
            return await BuildReplayOrConflictAsync(
                existing,
                payment.Id,
                invoice.Id,
                request.Amount,
                explicitLines,
                ct
            );
        }

        if (payment.Status == PaymentStatus.Voided || invoice.Status == InvoiceStatus.Voided)
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["finance.voidedRecordCannotAllocate"]
            );
        if (
            !string.Equals(
                payment.CurrencyCode,
                invoice.CurrencyCode,
                StringComparison.OrdinalIgnoreCase
            )
        )
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.currencyMismatch"]);
        if (payment.PayerContactId != invoice.PayerContactId)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.payerMismatch"]);
        if (
            payment.ReservationId.HasValue
            && invoice.ReservationId.HasValue
            && payment.ReservationId != invoice.ReservationId
        )
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.reservationMismatch"]);
        if (
            payment.FacilityResourceProfileId.HasValue
            && invoice.FacilityResourceProfileId.HasValue
            && payment.FacilityResourceProfileId != invoice.FacilityResourceProfileId
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["finance.resourceProfileMismatch"]
            );
        }
        if (
            request.Amount > payment.UnallocatedAmount
            || request.Amount > invoice.OutstandingAmount
        )
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["finance.allocationExceedsBalance"]
            );

        return await CommitAllocationAsync(
            tenant.Value,
            payment,
            invoice,
            request.Amount,
            idempotencyKey.Value,
            linePlanResult.Value,
            explicitLines,
            ct
        );
    }
}
