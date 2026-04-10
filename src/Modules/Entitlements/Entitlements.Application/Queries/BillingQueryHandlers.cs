using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

// ─────────────────────────────────────────────────────────────────────────────
//  GetInvoicesQueryHandler
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Returns paginated invoices.
/// Admin can filter by tenantId; super-admin can pass null to see all.
/// </summary>
public sealed class GetInvoicesQueryHandler
    : IQueryHandler<GetInvoicesQuery, PagedResult<InvoiceListResponse>>
{
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetInvoicesQueryHandler(
        IInvoiceRepository invoiceRepo,
        IIdEncryptionService idEncryption,
        IMapper mapper)
    {
        _invoiceRepo = invoiceRepo;
        _idEncryption = idEncryption;
        _mapper = mapper;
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

        return new PagedResult<InvoiceListResponse>(
            _mapper.Map<List<InvoiceListResponse>>(items),
            total,
            request.Page,
            request.PageSize);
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
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetInvoiceByIdQueryHandler(
        IInvoiceRepository invoiceRepo,
        IIdEncryptionService idEncryption,
        IMapper mapper)
    {
        _invoiceRepo = invoiceRepo;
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

        return _mapper.Map<InvoiceResponse>(invoice);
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
        // Decrypt tenant ID (required for transactions)
        if (string.IsNullOrWhiteSpace(request.TenantId))
            return Error.Validation(ErrorCodes.InvalidId, "Tenant ID is required.");

        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");

        var allTransactions = await _transactionRepo.GetByTenantAsync(tenantId, ct);

        var paged = allTransactions
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();

        return new PagedResult<PaymentTransactionResponse>(
            _mapper.Map<List<PaymentTransactionResponse>>(paged),
            allTransactions.Count,
            request.Page,
            request.PageSize);
    }
}
