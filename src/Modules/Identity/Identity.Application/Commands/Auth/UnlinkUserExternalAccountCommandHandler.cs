using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handles unlinking an external identity provider account from a User account.
/// </summary>
public sealed class UnlinkUserExternalAccountCommandHandler(
    IExternalLoginRepository externalLoginRepo,
    IIdentityUnitOfWork unitOfWork
) : IRequestHandler<UnlinkUserExternalAccountCommand, Result>
{
    /// <summary>
    /// Handles removing an external login link from the specified user account.
    /// </summary>
    public async Task<Result> Handle(UnlinkUserExternalAccountCommand request, CancellationToken ct)
    {
        var login = await externalLoginRepo.GetByIdAsync(request.ExternalLoginId, ct);
        if (login is null || login.UserId != request.UserId)
            return Error.NotFound("External login not found or does not belong to you");

        externalLoginRepo.Delete(login);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
