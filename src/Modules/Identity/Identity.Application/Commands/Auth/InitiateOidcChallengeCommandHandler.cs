using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command handler for <see cref="InitiateOidcChallengeCommand"/>.
/// </summary>
public sealed class InitiateOidcChallengeCommandHandler
    : IRequestHandler<InitiateOidcChallengeCommand, Result<OidcChallengeResultDto>>
{
    private readonly IOidcClientService _oidcClientService;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of the <see cref="InitiateOidcChallengeCommandHandler"/> class.
    /// </summary>
    public InitiateOidcChallengeCommandHandler(
        IOidcClientService oidcClientService,
        IIdEncryptionService idEncryption
    )
    {
        _oidcClientService = oidcClientService;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Generates an OIDC authorization challenge URL and PKCE parameters for the specified provider.
    /// </summary>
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

            var hasContext =
                !string.IsNullOrWhiteSpace(request.ReturnOrigin)
                || !string.IsNullOrWhiteSpace(request.ReturnPath)
                || !string.IsNullOrWhiteSpace(request.TargetTenantId)
                || !string.IsNullOrWhiteSpace(request.TargetTenantCode)
                || request.StaySignedIn
                || !string.IsNullOrWhiteSpace(request.BrowserBindingHash)
                || !string.IsNullOrWhiteSpace(request.ApiTxNonceHash);

            var result = hasContext
                ? await _oidcClientService.CreateChallengeWithContextAsync(
                    providerIdGuid.Value,
                    request.CallbackUrl,
                    new ExternalLoginInitiationContext(
                        request.ReturnOrigin,
                        request.ReturnPath,
                        request.TargetTenantId,
                        request.TargetTenantCode,
                        request.StaySignedIn,
                        BrowserBindingHash: request.BrowserBindingHash,
                        ApiTxNonceHash: request.ApiTxNonceHash
                    ),
                    ct: ct
                )
                : await _oidcClientService.CreateChallengeAsync(
                    providerIdGuid.Value,
                    request.CallbackUrl,
                    ct: ct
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
