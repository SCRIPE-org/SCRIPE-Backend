using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.ValidateOidcClientCredentials;

/// <summary>
/// Re-checks live <c>OAuthApplication.IsActive</c>, soft-delete state, and owning tenant activity
/// before OpenIddict issues a <c>client_credentials</c> access token.
/// </summary>
public sealed class ValidateOidcClientCredentialsQueryHandler
    : IRequestHandler<
        ValidateOidcClientCredentialsQuery,
        Result<OidcClientCredentialsValidationDto>
    >
{
    private readonly IOAuthApplicationRepository _oauthApplicationRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="ValidateOidcClientCredentialsQueryHandler"/>.
    /// </summary>
    public ValidateOidcClientCredentialsQueryHandler(
        IOAuthApplicationRepository oauthApplicationRepository,
        ITenantRepository tenantRepository,
        ILocalizer localizer
    )
    {
        _oauthApplicationRepository = oauthApplicationRepository;
        _tenantRepository = tenantRepository;
        _l = localizer;
    }

    /// <inheritdoc />
    public async Task<Result<OidcClientCredentialsValidationDto>> Handle(
        ValidateOidcClientCredentialsQuery request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.ClientId))
        {
            return Result.Failure<OidcClientCredentialsValidationDto>(
                Error.Unauthorized(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );
        }

        var app = await _oauthApplicationRepository.GetByClientIdIgnoreFiltersAsync(
            request.ClientId,
            ct
        );
        if (app is null || app.IsDeleted || !app.IsActive)
        {
            return Result.Failure<OidcClientCredentialsValidationDto>(
                Error.Unauthorized(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );
        }

        if (
            app.TenantId.HasValue
            && !await _tenantRepository.IsActiveTenantAsync(app.TenantId.Value, ct)
        )
        {
            return Result.Failure<OidcClientCredentialsValidationDto>(
                Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"])
            );
        }

        return Result.Success(
            new OidcClientCredentialsValidationDto(
                app.ClientId,
                app.DisplayName,
                app.AccessTokenLifetimeMinutes,
                app.TenantId
            )
        );
    }
}
