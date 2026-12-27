using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="UnlinkUserExternalAccountCommand"/>. Sudo elevation is enforced by the
/// security pipeline; this handler additionally refuses to remove the account's last sign-in method.
/// </summary>
public sealed class UnlinkUserExternalAccountCommandHandler(
    IExternalLoginRepository externalLoginRepo,
    IIdentityUnitOfWork unitOfWork,
    IUserRepository userRepository,
    IUserPasskeyRepository passkeyRepository
) : IRequestHandler<UnlinkUserExternalAccountCommand, Result>
{
    /// <inheritdoc />
    public async Task<Result> Handle(UnlinkUserExternalAccountCommand request, CancellationToken ct)
    {
        var login = await externalLoginRepo.GetByIdAsync(request.ExternalLoginId, ct);
        if (login is null || login.UserId != request.UserId)
            return Error.NotFound("External login not found or does not belong to you");

        // Lockout prevention: never strip the only way to sign in.
        var user =
            await userRepository.GetByIdAsync(request.UserId, ct)
            ?? await userRepository.GetByIdIgnoreFiltersAsync(request.UserId, ct);
        if (user is null)
            return Error.NotFound("User not found");

        var hasPassword = !string.IsNullOrWhiteSpace(user.PasswordHash);
        var passkeyCount = await passkeyRepository.CountByUserIdAsync(request.UserId, ct);
        var linkCount = await externalLoginRepo.CountByUserIdAsync(request.UserId, ct);
        if (!hasPassword && passkeyCount == 0 && linkCount <= 1)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "You cannot remove your only sign-in method. Set a password or register a passkey first."
            );
        }

        externalLoginRepo.Delete(login);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
