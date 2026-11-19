using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="UnlinkUserExternalAccountCommand"/>. Refuses to remove the account's last
/// sign-in method (no password and no other external login or verified phone).
/// </summary>
public sealed class UnlinkUserExternalAccountCommandHandler(
    IExternalLoginRepository externalLoginRepo,
    IIdentityUnitOfWork unitOfWork,
    IUserRepository userRepository
) : IRequestHandler<UnlinkUserExternalAccountCommand, Result>
{
    /// <inheritdoc />
    public async Task<Result> Handle(UnlinkUserExternalAccountCommand request, CancellationToken ct)
    {
        var login = await externalLoginRepo.GetByIdAsync(request.ExternalLoginId, ct);
        if (login is null || login.UserId != request.UserId)
            return Error.NotFound("External login not found or does not belong to you");

        var user = await userRepository.GetByIdAsync(request.UserId, ct);
        if (user is null)
            return Error.NotFound("User not found");

        var hasPassword = !string.IsNullOrWhiteSpace(user.PasswordHash);
        var hasPhoneOtp = user.IsPhoneVerified && !string.IsNullOrWhiteSpace(user.PhoneNumber);
        var linkCount = await externalLoginRepo.CountByUserIdAsync(request.UserId, ct);
        if (!hasPassword && !hasPhoneOtp && linkCount <= 1)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "You cannot remove your only sign-in method. Set a password first."
            );
        }

        externalLoginRepo.Delete(login);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
