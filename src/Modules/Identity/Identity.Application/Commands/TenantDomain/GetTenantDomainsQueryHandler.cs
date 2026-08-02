using System.Security.Cryptography;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Settings;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.TenantDomain;


// ═══════════════════════════════════════════════════════════════
//  GET TENANT DOMAINS (Query)
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Executes read operations to resolve the <see cref="GetTenantDomains"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetTenantDomainsQueryHandler
    : IRequestHandler<GetTenantDomainsQuery, Result<TenantDomainsListResponse>>
{
    private readonly ITenantDomainRepository _domainRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly Core.Application.Settings.TenancySettings _tenancySettings;

    public GetTenantDomainsQueryHandler(
        ITenantDomainRepository domainRepo,
        IIdEncryptionService idEncryption,
        ILocalizer l,
        Microsoft.Extensions.Options.IOptions<Core.Application.Settings.TenancySettings> tenancySettings)
    {
        _domainRepo = domainRepo;
        _idEncryption = idEncryption;
        _l = l;
        _tenancySettings = tenancySettings.Value;
    }

    public async Task<Result<TenantDomainsListResponse>> Handle(
        GetTenantDomainsQuery request, CancellationToken ct)
    {
        var tenantIdDecrypted = _idEncryption.TryDecrypt(request.TenantId);
        if (tenantIdDecrypted is null || tenantIdDecrypted == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("tenant"));
        var tenantId = tenantIdDecrypted.Value;

        var domains = await _domainRepo.GetByTenantIdAsync(tenantId, ct);

        var domainResponses = domains.Select(d => new TenantDomainResponse(
            _idEncryption.Encrypt(d.Id),
            d.Domain,
            d.Type,
            d.IsPrimary,
            d.IsVerified,
            d.VerificationToken,
            d.VerifiedAt,
            d.CreatedAt
        )).ToList().AsReadOnly();

        return new TenantDomainsListResponse(domainResponses, _tenancySettings.CnameTarget, _tenancySettings.VerificationPrefix);
    }
}
