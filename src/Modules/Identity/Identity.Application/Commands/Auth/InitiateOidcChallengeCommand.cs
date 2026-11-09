using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Defines utility methods and parameters for the Oidc Challenge Result Dto component within the identity, billing, or system layers.
/// </summary>
public sealed record OidcChallengeResultDto(
    string AuthorizationUrl,
    string CodeVerifier,
    string State
);

/// <summary>
/// Command payload record used to execute state changes for initiate oidc challenge command.
/// Contains fields such as ProviderId, CallbackUrl.
/// </summary>
public sealed record InitiateOidcChallengeCommand(
    string ProviderId, // Encrypted
    string CallbackUrl
) : ICommand<OidcChallengeResultDto>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Executes the business operations for processing the <see cref="InitiateOidcChallenge"/> command.
/// Integrates with ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class InitiateOidcChallengeCommandHandler
    : IRequestHandler<InitiateOidcChallengeCommand, Result<OidcChallengeResultDto>>
{
    private readonly IOidcClientService _oidcClientService;
    private readonly IIdEncryptionService _idEncryption;

    public InitiateOidcChallengeCommandHandler(
        IOidcClientService oidcClientService,
        IIdEncryptionService idEncryption
    )
    {
        _oidcClientService = oidcClientService;
        _idEncryption = idEncryption;
    }

    public async Task<Result<OidcChallengeResultDto>> Handle(
        InitiateOidcChallengeCommand request,
        CancellationToken ct
    )
    {
        try
        {
            var providerIdGuid = _idEncryption.TryDecrypt(request.ProviderId);
            if (providerIdGuid is null)
            {
                return Result.Failure<OidcChallengeResultDto>(
                    Error.Validation(ErrorCodes.InvalidId, "Invalid provider id")
                );
            }
            var result = await _oidcClientService.CreateChallengeAsync(
                providerIdGuid.Value,
                request.CallbackUrl
            );

            return new OidcChallengeResultDto(
                AuthorizationUrl: result.AuthorizationUrl,
                CodeVerifier: result.CodeVerifier,
                State: result.State
            );
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<OidcChallengeResultDto>(
                Error.Validation(ErrorCodes.ValidationFailed, ex.Message)
            );
        }
    }
}
