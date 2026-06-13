using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Leads;

/// <summary>Handler for GetLeadsQuery — paginated list for the admin panel.</summary>
public sealed class GetLeadsQueryHandler
    : IRequestHandler<GetLeadsQuery, Result<PagedResult<PlatformLeadListResponse>>>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetLeadsQueryHandler(
        IPlatformLeadRepository leadRepository,
        IIdEncryptionService idEncryption)
    {
        _leadRepository = leadRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<PlatformLeadListResponse>>> Handle(
        GetLeadsQuery request,
        CancellationToken ct)
    {
        var pageSize = Math.Min(request.PageSize, 100);
        var (items, total) = await _leadRepository.GetPagedAsync(
            request.Page, pageSize, request.Status, request.Search, ct);

        var dtos = items.Select(l => new PlatformLeadListResponse(
            Id:              _idEncryption.Encrypt(l.Id),
            CompanyName:     l.CompanyName,
            ContactName:     l.ContactName,
            Email:           l.Email,
            Phone:           l.Phone,
            EditionKey:      l.EditionKey,
            Status:          l.Status.ToString(),
            Source:          l.Source.ToString(),
            RequestedAt:     l.RequestedAt,
            BusinessType:    l.BusinessType,
            TeamSize:        l.TeamSize,
            PrimaryPriority: l.PrimaryPriority
        )).ToList();

        return new PagedResult<PlatformLeadListResponse>(dtos, total, request.Page, pageSize);
    }
}

/// <summary>Handler for GetLeadByIdQuery — full detail for the admin detail panel.</summary>
public sealed class GetLeadByIdQueryHandler
    : IRequestHandler<GetLeadByIdQuery, Result<PlatformLeadResponse>>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetLeadByIdQueryHandler(
        IPlatformLeadRepository leadRepository,
        IIdEncryptionService idEncryption)
    {
        _leadRepository = leadRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PlatformLeadResponse>> Handle(
        GetLeadByIdQuery request,
        CancellationToken ct)
    {
        var rawId = _idEncryption.TryDecrypt(request.LeadId);
        if (rawId == null)
            return Error.Validation("invalid_id", "Invalid lead ID.");

        var lead = await _leadRepository.GetByIdAsync(rawId.Value, ct);
        if (lead == null)
            return Error.NotFound("lead_not_found", "Lead not found.");

        return new PlatformLeadResponse(
            Id:                  _idEncryption.Encrypt(lead.Id),
            CompanyName:         lead.CompanyName,
            ContactName:         lead.ContactName,
            Email:               lead.Email,
            Phone:               lead.Phone,
            EditionKey:          lead.EditionKey,
            Message:             lead.Message,
            Status:              lead.Status.ToString(),
            Source:              lead.Source.ToString(),
            RequestedAt:         lead.RequestedAt,
            UpdatedAt:           lead.UpdatedAt,
            ConvertedAt:         lead.ConvertedAt,
            ConvertedToTenantId: lead.ConvertedToTenantId,
            AssignedToAdminId:   lead.AssignedToAdminId,
            Notes:               lead.Notes,
            BusinessType:        lead.BusinessType,
            TeamSize:            lead.TeamSize,
            PrimaryPriority:     lead.PrimaryPriority
        );
    }
}
