using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

public sealed record OidcChallengeResultDto(
    string AuthorizationUrl,
    string CodeVerifier,
    string State
);

public sealed record InitiateOidcChallengeCommand(
    string ProviderId, // Encrypted
    string CallbackUrl
) : ICommand<OidcChallengeResultDto>;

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
            var providerIdGuid = _idEncryption.Decrypt(request.ProviderId);
            var result = await _oidcClientService.CreateChallengeAsync(providerIdGuid, request.CallbackUrl);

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
