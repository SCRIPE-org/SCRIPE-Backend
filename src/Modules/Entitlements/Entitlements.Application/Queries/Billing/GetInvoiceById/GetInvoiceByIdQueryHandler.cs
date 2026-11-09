using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Billing.GetInvoiceById;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Billing.GetInvoiceById;

/// <summary>
/// Returns full invoice detail including line items and payment transactions.
/// </summary>
public sealed class GetInvoiceByIdQueryHandler
    : IRequestHandler<GetInvoiceByIdQuery, Result<InvoiceResponse>>
{
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly IPermissionChecker _permissionChecker;

    public GetInvoiceByIdQueryHandler(
        IInvoiceRepository invoiceRepo,
        ITenantInfoResolver tenantInfoResolver,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        IPermissionChecker permissionChecker
    )
    {
        _invoiceRepo = invoiceRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _permissionChecker = permissionChecker;
    }

    public async Task<Result<InvoiceResponse>> Handle(
        GetInvoiceByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid invoice ID.");
        var id = decryptedId.Value;

        var invoice = await _invoiceRepo.GetByIdAsync(id, ct);
        if (invoice == null || invoice.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, "Invoice not found.");

        // Ownership gate. The global query filter already scopes this read, but
        // an invoice is financial data and the encrypted id is obfuscation, not
        // authorization — so the boundary is asserted explicitly here too, and a
        // failure is reported as NotFound rather than Forbidden to avoid
        // confirming that the id exists in another tenant.
        if (!await _permissionChecker.CanAccessTenantAsync(invoice.TenantId, ct))
            return Error.NotFound(ErrorCodes.NotFound, "Invoice not found.");

        // Resolve tenant name
        var tenantInfo = await _tenantInfoResolver.GetByIdAsync(invoice.TenantId, ct);
        var tenantName = tenantInfo?.Name ?? "Unknown";

        var mapped = _mapper.Map<InvoiceResponse>(invoice);
        // Inject tenant name from cross-entity data.
        return mapped with { TenantName = tenantName };
    }
}
