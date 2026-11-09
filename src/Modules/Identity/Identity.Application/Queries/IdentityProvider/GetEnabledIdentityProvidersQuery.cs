using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Queries.IdentityProvider;

/// <summary>
/// Defines utility methods and parameters for the Enabled Identity Provider Dto component within the identity, billing, or system layers.
/// </summary>
public sealed record EnabledIdentityProviderDto(
    string Id,
    string Name,
    string Slug,
    string Protocol,
    string? IconUrl,
    string? ButtonColor,
    string? ButtonLabel,
    int DisplayOrder
);

/// <summary>
/// Query criteria record used to fetch records for get enabled identity providers query.
/// Contains fields such as TenantId, IsAdminFlow, Mode.
/// </summary>
public sealed record GetEnabledIdentityProvidersQuery(
    Guid? TenantId,
    bool IsAdminFlow,
    string Mode = "inherit"
) : IQuery<Result<IReadOnlyList<EnabledIdentityProviderDto>>>;

/// <summary>
/// Executes read operations to resolve the <see cref="GetEnabledIdentityProviders"/> query.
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
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDownloadService _downloadService;
    private readonly ILogger<GetEnabledIdentityProvidersQueryHandler> _logger;

    public GetEnabledIdentityProvidersQueryHandler(
        IIdentityProviderRepository idpRepository,
        IIdEncryptionService idEncryption,
        IDownloadService downloadService,
        ILogger<GetEnabledIdentityProvidersQueryHandler> logger
    )
    {
        _idpRepository = idpRepository;
        _idEncryption = idEncryption;
        _downloadService = downloadService;
        _logger = logger;
    }

    public async Task<Result<IReadOnlyList<EnabledIdentityProviderDto>>> Handle(
        GetEnabledIdentityProvidersQuery request,
        CancellationToken ct
    )
    {
        var providers = request.IsAdminFlow
            ? await _idpRepository.GetEnabledForAdminsAsync(request.TenantId, request.Mode, ct)
            : await _idpRepository.GetEnabledForUsersAsync(request.TenantId, request.Mode, ct);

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
                DisplayOrder: p.DisplayOrder
            ))
        );

        return Result.Success<IReadOnlyList<EnabledIdentityProviderDto>>(result);
    }
}
