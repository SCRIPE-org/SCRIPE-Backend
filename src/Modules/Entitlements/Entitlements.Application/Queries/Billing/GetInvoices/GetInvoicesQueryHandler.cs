using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Billing.GetInvoices;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Billing.GetInvoices;

/// <summary>
/// Returns paginated invoices.
/// Admin can filter by tenantId; super-admin can pass null to see all.
/// </summary>
public sealed class GetInvoicesQueryHandler
    : IRequestHandler<GetInvoicesQuery, Result<PagedResult<InvoiceListResponse>>>
{
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IIdEncryptionService _idEncryption;

    public GetInvoicesQueryHandler(
        IInvoiceRepository invoiceRepo,
        ITenantInfoResolver tenantInfoResolver,
        IIdEncryptionService idEncryption
    )
    {
        _invoiceRepo = invoiceRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<InvoiceListResponse>>> Handle(
        GetInvoicesQuery request,
        CancellationToken ct
    )
    {
        // Decrypt optional tenant ID filter
        Guid? tenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            var decryptedId = _idEncryption.TryDecrypt(request.TenantId);
            if (decryptedId is null || decryptedId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
            var id = decryptedId.Value;
            tenantId = id;
        }

        var (items, total) = await _invoiceRepo.GetPagedByTenantAsync(
            tenantId,
            request.Status,
            request.Page,
            request.PageSize,
            ct
        );

        // Batch-resolve tenant names to avoid N+1
        var tenantIds = items.Select(i => i.TenantId).Distinct().ToList();
        var tenantInfoMap = await _tenantInfoResolver.GetByIdsAsync(tenantIds, ct);
        var tenantNameMap = tenantInfoMap.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Name);

        var dtos = items
            .Select(i => new InvoiceListResponse(
                _idEncryption.Encrypt(i.Id),
                _idEncryption.Encrypt(i.TenantId),
                tenantNameMap.GetValueOrDefault(i.TenantId, "Unknown"),
                i.InvoiceNumber,
                i.Currency.ToString(),
                i.Total,
                i.Status.ToString(),
                i.DueDate,
                i.PaidAt,
                i.BillingCycle.ToString(),
                i.CreatedAt
            ))
            .ToList();

        return new PagedResult<InvoiceListResponse>(dtos, total, request.Page, request.PageSize);
    }
}
