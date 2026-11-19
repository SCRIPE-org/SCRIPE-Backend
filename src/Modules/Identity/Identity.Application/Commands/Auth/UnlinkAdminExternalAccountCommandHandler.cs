using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="UnlinkAdminExternalAccountCommand"/>. Sudo elevation is enforced by the
/// security pipeline; this handler additionally refuses to remove the account's last sign-in method.
/// </summary>
public sealed class UnlinkAdminExternalAccountCommandHandler(
    IExternalLoginRepository externalLoginRepo,
    IIdentityUnitOfWork unitOfWork,
    IAdminRepository adminRepository,
    IAdminPasskeyRepository passkeyRepository
) : IRequestHandler<UnlinkAdminExternalAccountCommand, Result>
{
    /// <inheritdoc />
    public async Task<Result> Handle(
        UnlinkAdminExternalAccountCommand request,
        CancellationToken ct
    )
    {
        var login = await externalLoginRepo.GetByIdAsync(request.ExternalLoginId, ct);
        if (login is null || login.AdminId != request.AdminId)
            return Error.NotFound("External login not found or does not belong to you");

        // Lockout prevention: never strip the only way to sign in.
        var admin =
            await adminRepository.GetByIdAsync(request.AdminId, ct)
            ?? await adminRepository.GetByIdIgnoreFiltersAsync(request.AdminId, ct);
        if (admin is null)
            return Error.NotFound("Admin not found");

        var hasPassword = !string.IsNullOrWhiteSpace(admin.PasswordHash);
        var passkeyCount = await passkeyRepository.CountByAdminIdAsync(request.AdminId, ct);
        var linkCount = await externalLoginRepo.CountByAdminIdAsync(request.AdminId, ct);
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
