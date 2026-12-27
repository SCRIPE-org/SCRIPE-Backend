using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Queries.IdentityProvider;

/// <summary>
/// Executes read operations to resolve the <see cref="GetEnabledIdentityProvidersQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// This query is served to anonymous, pre-login callers (see OidcClientController), so IconUrl is
/// resolved to a download-session URL the same way CustomizationController does for tenant branding —
/// a raw storage path is unusable pre-auth since /api/files/* and DownloadsController.CreateSession
/// both require [Authorize].
/// </summary>
public sealed class GetEnabledIdentityProvidersQueryHandler
    : IRequestHandler<
        GetEnabledIdentityProvidersQuery,
        Result<IReadOnlyList<EnabledIdentityProviderDto>>
    >
{
    private static readonly TimeSpan IconSessionExpiration = TimeSpan.FromHours(24);

    private readonly IIdentityProviderRepository _idpRepository;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDownloadService _downloadService;
    private readonly ILogger<GetEnabledIdentityProvidersQueryHandler> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="GetEnabledIdentityProvidersQueryHandler"/>.
    /// </summary>
    /// <param name="idpRepository">Repository for querying configured external identity providers.</param>
    /// <param name="tenantRepository">Repository used to validate the tenant and read its server-side IdP mode.</param>
    /// <param name="idEncryption">Service for encrypting internal entity identifiers.</param>
    /// <param name="downloadService">Service for generating secure download session URLs.</param>
    /// <param name="logger">Logger for diagnostic telemetry.</param>
    public GetEnabledIdentityProvidersQueryHandler(
        IIdentityProviderRepository idpRepository,
        IIdEncryptionService idEncryption,
        IDownloadService downloadService,
        ILogger<GetEnabledIdentityProvidersQueryHandler> logger,
        ITenantRepository? tenantRepository = null
    )
    {
        _idpRepository = idpRepository;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _downloadService = downloadService;
        _logger = logger;
    }

    /// <summary>
    /// Handles <see cref="GetEnabledIdentityProvidersQuery"/> and returns the query result.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution output.</returns>
    public async Task<Result<IReadOnlyList<EnabledIdentityProviderDto>>> Handle(
        GetEnabledIdentityProvidersQuery request,
        CancellationToken ct
    )
    {
        // BAM-04: the caller-supplied Mode is NEVER trusted (this endpoint is anonymous). The tenant
        // must exist and be active, and its identityProviderMode is read server-side. An unknown or
        // inactive tenant is an error, never a silent fallback to the platform provider list.
        var mode = "inherit";
        if (request.TenantId.HasValue)
        {
            if (_tenantRepository is null)
                return Error.NotFound(ErrorCodes.NotFound, "Tenant not found");
            var tenant = await _tenantRepository.GetByIdWithSettingsAsync(
                request.TenantId.Value,
                ct
            );
            if (tenant is null || tenant.IsDeleted || !tenant.IsActive || tenant.IsSuspended)
            {
                return Error.NotFound(ErrorCodes.NotFound, "Tenant not found");
            }

            mode = tenant.Settings?.IdentityProviderMode ?? "inherit";
        }

        var providers = request.IsOperationalUserFlow
            ? await _idpRepository.GetEnabledForOperationalUsersAsync(request.TenantId, mode, ct)
            : await _idpRepository.GetEnabledForCustomerAccountsAsync(request.TenantId, mode, ct);

        var result = await Task.WhenAll(
            providers.Select(async p => new EnabledIdentityProviderDto(
                Id: _idEncryption.Encrypt(p.Id),
                Name: p.Name,
                Slug: p.Slug,
                Protocol: p.Protocol,
                IconUrl: await DownloadSessionUrlResolver.ToSessionUrlAsync(
                    _downloadService,
                    p.IconUrl,
                    IconSessionExpiration,
                    _logger,
                    ct
                ),
                ButtonColor: p.ButtonColor,
                ButtonLabel: p.ButtonLabel,
                DisplayOrder: p.DisplayOrder,
                IsActive: p.IsActive,
                TrustIdpMfa: p.TrustIdpMfa,
                Scope: p.TenantId.HasValue ? "Organization" : "Global"
            ))
        );

        return Result.Success<IReadOnlyList<EnabledIdentityProviderDto>>(result);
    }
}
