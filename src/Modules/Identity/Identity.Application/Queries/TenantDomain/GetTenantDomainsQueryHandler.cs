using System.Security.Cryptography;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Application.Queries.TenantDomain;

// ═══════════════════════════════════════════════════════════════
//  GET TENANT DOMAINS (Query)
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Executes read operations to resolve the <see cref="GetTenantDomainsQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetTenantDomainsQueryHandler
    : IRequestHandler<GetTenantDomainsQuery, Result<TenantDomainsListResponse>>
{
    private readonly ITenantDomainRepository _domainRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly Core.Application.Settings.TenancySettings _tenancySettings;

    /// <summary>
    /// Initializes a new instance of <see cref="GetTenantDomainsQueryHandler"/>.
    /// </summary>
    /// <param name="domainRepo">Repository for resolving tenant custom domain records.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="l">Service for resolving localized messages and error descriptions.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="tenancySettings">Configured multi-tenancy platform settings.</param>
    public GetTenantDomainsQueryHandler(
        ITenantDomainRepository domainRepo,
        IIdEncryptionService idEncryption,
        ILocalizer l,
        ICurrentUser currentUser,
        Microsoft.Extensions.Options.IOptions<Core.Application.Settings.TenancySettings> tenancySettings
    )
    {
        _domainRepo = domainRepo;
        _idEncryption = idEncryption;
        _l = l;
        _currentUser = currentUser;
        _tenancySettings = tenancySettings.Value;
    }

    /// <summary>
    /// Handles <see cref="GetTenantDomainsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<TenantDomainsListResponse>> Handle(
        GetTenantDomainsQuery request,
        CancellationToken ct
    )
    {
        var tenantIdDecrypted = _idEncryption.TryDecrypt(request.TenantId);
        if (tenantIdDecrypted is null || tenantIdDecrypted == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("tenant"));
        var tenantId = tenantIdDecrypted.Value;

        // The repository call below bypasses the ambient tenant filter (AsNoTrackingIgnoreFilters),
        // filtered only by the requested tenantId — without this explicit check, any admin holding
        // the ordinary tenants.view permission could read ANY OTHER tenant's domain list, including
        // VerificationToken (the DNS-ownership-proof secret), by changing the route id. Same class
        // as AddTenantDomainCommandHandler's guard (NEW-P0-11) — and the same null-TenantId gap: a
        // null claim isn't "trusted", it's an ordinary global role that never cleared
        // IsSystemProtectedAdmin, so that caller must clear the same bar instead of skipping the
        // check entirely.
        if (_currentUser.TenantId.HasValue)
        {
            if (tenantId != _currentUser.TenantId)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }
        else if (!_currentUser.IsSystemProtectedAdmin)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var domains = await _domainRepo.GetByTenantIdAsync(tenantId, ct);

        var domainResponses = domains
            .Select(d => new TenantDomainResponse(
                _idEncryption.Encrypt(d.Id),
                d.Domain,
                d.Type,
                d.IsPrimary,
                d.IsVerified,
                d.VerificationToken,
                d.VerifiedAt,
                d.CreatedAt,
                d.RedirectTo,
                d.RedirectStatusCode
            ))
            .ToList()
            .AsReadOnly();

        return new TenantDomainsListResponse(
            domainResponses,
            _tenancySettings.CnameTarget,
            _tenancySettings.VerificationPrefix
        );
    }
}

