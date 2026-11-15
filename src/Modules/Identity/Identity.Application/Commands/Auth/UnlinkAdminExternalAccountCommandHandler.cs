using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handles unlinking an external identity provider account from an Admin account.
/// </summary>
public sealed class UnlinkAdminExternalAccountCommandHandler(
    IExternalLoginRepository externalLoginRepo,
    IIdentityUnitOfWork unitOfWork
) : IRequestHandler<UnlinkAdminExternalAccountCommand, Result>
{
    /// <summary>
    /// Handles removing an external login link from the current admin account.
    /// </summary>
    public async Task<Result> Handle(
        UnlinkAdminExternalAccountCommand request,
        CancellationToken ct
    )
    {
        var login = await externalLoginRepo.GetByIdAsync(request.ExternalLoginId, ct);
        if (login is null || login.AdminId != request.AdminId)
            return Error.NotFound("External login not found or does not belong to you");

        externalLoginRepo.Delete(login);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
