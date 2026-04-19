using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;


namespace Entitlements.Application.Queries;

/// <summary>
/// Returns paginated invoices.
/// Admin can filter by tenantId; super-admin can pass null to see all.
/// </summary>
public sealed class GetInvoicesQueryHandler
    : IQueryHandler<GetInvoicesQuery, PagedResult<InvoiceListResponse>>
{
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IIdEncryptionService _idEncryption;

    public GetInvoicesQueryHandler(
        IInvoiceRepository invoiceRepo,
        ITenantInfoResolver tenantInfoResolver,
        IIdEncryptionService idEncryption)
    {
        _invoiceRepo = invoiceRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<InvoiceListResponse>>> Handle(
        GetInvoicesQuery request, CancellationToken ct)
    {
        // Decrypt optional tenant ID filter
        Guid? tenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            var id = _idEncryption.Decrypt(request.TenantId);
            if (id == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
            tenantId = id;
        }

        var (items, total) = await _invoiceRepo.GetPagedByTenantAsync(
            tenantId, request.Status, request.Page, request.PageSize, ct);

        // Batch-resolve tenant names to avoid N+1
        var tenantIds = items.Select(i => i.TenantId).Distinct().ToList();
        var tenantInfoMap = await _tenantInfoResolver.GetByIdsAsync(tenantIds, ct);
        var tenantNameMap = tenantInfoMap.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Name);

        var dtos = items.Select(i => new InvoiceListResponse(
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
        )).ToList();

        return new PagedResult<InvoiceListResponse>(dtos, total, request.Page, request.PageSize);
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  GetInvoiceByIdQueryHandler
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Returns full invoice detail including line items and payment transactions.
/// </summary>
public sealed class GetInvoiceByIdQueryHandler
    : IQueryHandler<GetInvoiceByIdQuery, InvoiceResponse>
{
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetInvoiceByIdQueryHandler(
        IInvoiceRepository invoiceRepo,
        ITenantInfoResolver tenantInfoResolver,
        IIdEncryptionService idEncryption,
        IMapper mapper)
    {
        _invoiceRepo = invoiceRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<InvoiceResponse>> Handle(
        GetInvoiceByIdQuery request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid invoice ID.");

        var invoice = await _invoiceRepo.GetByIdAsync(id, ct);
        if (invoice == null || invoice.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, "Invoice not found.");

        // Resolve tenant name
        var tenantInfo = await _tenantInfoResolver.GetByIdAsync(invoice.TenantId, ct);
        var tenantName = tenantInfo?.Name ?? "Unknown";

        var mapped = _mapper.Map<InvoiceResponse>(invoice);
        // Inject tenant name (AutoMapper can't resolve cross-entity data)
        return mapped with { TenantName = tenantName };
    }
}

// ─────────────────────────────────────────────────────────────────────────────
//  GetTransactionsByTenantQueryHandler
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Returns paginated payment transactions for a tenant.
/// </summary>
public sealed class GetTransactionsByTenantQueryHandler
    : IQueryHandler<GetTransactionsByTenantQuery, PagedResult<PaymentTransactionResponse>>
{
    private readonly IPaymentTransactionRepository _transactionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetTransactionsByTenantQueryHandler(
        IPaymentTransactionRepository transactionRepo,
        IIdEncryptionService idEncryption,
        IMapper mapper)
    {
        _transactionRepo = transactionRepo;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<PaymentTransactionResponse>>> Handle(
        GetTransactionsByTenantQuery request, CancellationToken ct)
    {
        // Decrypt optional tenant ID filter
        Guid? tenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            var id = _idEncryption.Decrypt(request.TenantId);
            if (id == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
            tenantId = id;
        }

        var (items, totalCount) = await _transactionRepo.GetPagedByTenantAsync(
            tenantId, request.Page, request.PageSize, ct);

        return new PagedResult<PaymentTransactionResponse>(
            _mapper.Map<List<PaymentTransactionResponse>>(items),
            totalCount,
            request.Page,
            request.PageSize);
    }
}
