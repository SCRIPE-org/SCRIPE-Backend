using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;


// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
//  GetInvoiceByIdQueryHandler
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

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
