using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload used to redeem a short-lived SAML SSO login code minted by the ACS endpoint.
/// The code (and its bound state) are the only values that ever travel through the browser-navigated
/// SAML callback URL — the actual access/refresh tokens are returned here, in the response body.
/// </summary>
public sealed record CompleteSamlLoginCommand(string Code, string State)
    : ICommand<SamlAuthResult>,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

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

    public CompleteSamlLoginCommandHandler(ICacheService cache, ILocalizer localizer)
    {
        _cache = cache;
        _l = localizer;
    }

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
            EditionName: pending.EditionName
        );
    }
}
