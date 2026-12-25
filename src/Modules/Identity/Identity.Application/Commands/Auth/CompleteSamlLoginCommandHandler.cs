using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Executes the business operations for processing the <see cref="CompleteSamlLoginCommand"/>.
/// Looks up the pending login data cached by the ACS endpoint, validates the bound state,
/// and — on success — evicts the single-use code before returning the issued JWTs.
/// </summary>
public sealed class CompleteSamlLoginCommandHandler
    : IRequestHandler<CompleteSamlLoginCommand, Result<SamlAuthResult>>
{
    private const string CacheKeyPrefix = "saml-login-code:";

    private readonly ICacheService _cache;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="CompleteSamlLoginCommandHandler"/>.
    /// </summary>
    public CompleteSamlLoginCommandHandler(ICacheService cache, ILocalizer localizer)
    {
        _cache = cache;
        _l = localizer;
    }

    /// <summary>
    /// Redeems a short-lived SAML login code and returns issued tokens if valid.
    /// </summary>
    public async Task<Result<SamlAuthResult>> Handle(
        CompleteSamlLoginCommand request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrEmpty(request.Code) || string.IsNullOrEmpty(request.State))
        {
            return Result.Failure<SamlAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["auth.sessionExpired"])
            );
        }

        var cacheKey = CacheKeyPrefix + request.Code;
        var pending = await _cache.GetAsync<SamlPendingLoginData>(cacheKey, ct);

        // Single-use: evict immediately so the code cannot be replayed, regardless of outcome.
        await _cache.RemoveAsync(cacheKey, ct);

        if (
            pending == null
            || pending.Type
                is not (AccountPrincipalTypes.User or AccountPrincipalTypes.CustomerAccount)
            || !string.Equals(pending.State, request.State, StringComparison.Ordinal)
        )
        {
            return Result.Failure<SamlAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["auth.sessionExpired"])
            );
        }

        return new SamlAuthResult(
            AccessToken: pending.AccessToken,
            RefreshToken: pending.RefreshToken,
            Type: pending.Type,
            SubscriptionStatus: pending.SubscriptionStatus,
            GracePhase: pending.GracePhase,
            EditionName: pending.EditionName,
            Requires2FA: pending.Requires2FA,
            TwoFactorPendingToken: pending.TwoFactorPendingToken,
            ExpiresAt: pending.ExpiresAt,
            MustChangePassword: pending.MustChangePassword,
            StaySignedIn: pending.StaySignedIn,
            RequireMfaEnrollment: pending.RequireMfaEnrollment
        );
    }
}
