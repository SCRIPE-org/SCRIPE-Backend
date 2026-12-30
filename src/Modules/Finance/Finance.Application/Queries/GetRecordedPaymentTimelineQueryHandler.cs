using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Finance.Application.Queries;

/// <summary>Returns append-only allocation, receipt, and refund evidence for one scoped payment.</summary>
public sealed class GetRecordedPaymentTimelineQueryHandler
    : IRequestHandler<GetRecordedPaymentTimelineQuery, Result<RecordedPaymentTimelineResponse>>
{
    private const string Permission = "finance.payments.view";

    private readonly IRecordedPaymentRepository _payments;
    private readonly IPaymentAllocationRepository _allocations;
    private readonly IPaymentReceiptRepository _receipts;
    private readonly IPaymentRefundRepository _refunds;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly IContactReader _contacts;
    private readonly ILocalizer _l;
    private readonly IPaymentAllocationLineRepository? _allocationLines;
    private readonly IPaymentRefundLineRepository? _refundLines;

    [ActivatorUtilitiesConstructor]
    public GetRecordedPaymentTimelineQueryHandler(
        IRecordedPaymentRepository payments,
        IPaymentAllocationRepository allocations,
        IPaymentReceiptRepository receipts,
        IPaymentRefundRepository refunds,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IContactReader contacts,
        ILocalizer localizer,
        IPaymentAllocationLineRepository? allocationLines = null,
        IPaymentRefundLineRepository? refundLines = null
    )
    {
        _payments = payments;
        _allocations = allocations;
        _receipts = receipts;
        _refunds = refunds;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _contacts = contacts;
        _l = localizer;
        _allocationLines = allocationLines;
        _refundLines = refundLines;
    }

    public GetRecordedPaymentTimelineQueryHandler(
        IRecordedPaymentRepository payments,
        IPaymentAllocationRepository allocations,
        IPaymentReceiptRepository receipts,
        IPaymentRefundRepository refunds,
        FinanceOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IContactReader contacts,
        ILocalizer localizer
    )
        : this(
            payments,
            allocations,
            receipts,
            refunds,
            scope,
            currentUser,
            ids,
            contacts,
            localizer,
            null,
            null
        ) { }

    public async Task<Result<RecordedPaymentTimelineResponse>> Handle(
        GetRecordedPaymentTimelineQuery request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, Permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;
        var id = FinanceHandlerSupport.ResolveRequiredId(request.Id, _ids, _l);
        if (!id.IsSuccess)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);

        var payment = await _payments.GetByIdAsync(id.Value, ct);
        if (payment is null || payment.IsDeleted || payment.TenantId != tenant.Value)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);
        var scopeResult = await _scope.EnsureCanAccessPaymentAsync(tenant.Value, payment, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        var allocationRows = await _allocations.GetByPaymentIdAsync(payment.Id, ct);
        var receiptRows = await _receipts.GetByRecordedPaymentIdAsync(payment.Id, ct);
        var refundRows = await _refunds.GetByRecordedPaymentIdAsync(payment.Id, ct);

        var allocLinesByAlloc =
            _allocationLines is not null && allocationRows.Count > 0
                ? (
                    await _allocationLines.GetByAllocationIdsAsync(
                        allocationRows.Select(a => a.Id).ToArray(),
                        ct
                    )
                )
                    .Where(l => !l.IsDeleted && l.TenantId == tenant.Value)
                    .GroupBy(l => l.PaymentAllocationId)
                    .ToDictionary(g => g.Key, g => g.ToList())
                : new Dictionary<Guid, List<PaymentAllocationLine>>();

        var refundLinesByRefund =
            _refundLines is not null && refundRows.Count > 0
                ? (
                    await _refundLines.GetByRefundIdsAsync(
                        refundRows.Select(r => r.Id).ToArray(),
                        ct
                    )
                )
                    .Where(l => !l.IsDeleted && l.TenantId == tenant.Value)
                    .GroupBy(l => l.PaymentRefundId)
                    .ToDictionary(g => g.Key, g => g.ToList())
                : new Dictionary<Guid, List<PaymentRefundLine>>();

        var payerDisplayName = await FinanceQuerySupport.ResolveContactDisplayNameAsync(
            _contacts,
            tenant.Value,
            payment.PayerContactId,
            ct
        );

        return new RecordedPaymentTimelineResponse(
            FinanceResponseMapper.ToPayment(payment, _ids) with
            {
                PayerDisplayName = payerDisplayName,
            },
            allocationRows
                .Select(item =>
                {
                    IReadOnlyList<PaymentLineAttributionResponse>? lineDtos =
                        allocLinesByAlloc.TryGetValue(item.Id, out var ls)
                            ? ls.Select(l => new PaymentLineAttributionResponse(
                                    _ids.Encrypt(l.CustomerInvoiceLineId),
                                    l.Amount,
                                    FinanceResponseMapper.EncryptOptional(l.BranchId, _ids),
                                    FinanceResponseMapper.EncryptOptional(
                                        l.FacilityResourceProfileId,
                                        _ids
                                    )
                                ))
                                .ToArray()
                            : null;
                    return FinanceResponseMapper.ToAllocation(
                        item,
                        _ids,
                        lineAllocations: lineDtos
                    );
                })
                .ToArray(),
            receiptRows.Select(item => FinanceResponseMapper.ToReceipt(item, _ids)).ToArray(),
            refundRows
                .Select(item =>
                {
                    IReadOnlyList<PaymentLineAttributionResponse>? lineDtos =
                        refundLinesByRefund.TryGetValue(item.Id, out var ls)
                            ? ls.Select(l => new PaymentLineAttributionResponse(
                                    _ids.Encrypt(l.CustomerInvoiceLineId),
                                    l.Amount,
                                    FinanceResponseMapper.EncryptOptional(l.BranchId, _ids),
                                    FinanceResponseMapper.EncryptOptional(
                                        l.FacilityResourceProfileId,
                                        _ids
                                    )
                                ))
                                .ToArray()
                            : null;
                    return FinanceResponseMapper.ToRefund(item, _ids, lineRefunds: lineDtos);
                })
                .ToArray()
        );
    }
}
