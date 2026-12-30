using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="UnlinkCustomerAccountExternalAccountCommand"/>. Refuses to remove the account's last
/// sign-in method (no password and no other external login or verified phone).
/// </summary>
public sealed class UnlinkCustomerAccountExternalAccountCommandHandler(
    IExternalLoginRepository externalLoginRepo,
    IIdentityUnitOfWork unitOfWork,
    ICustomerAccountRepository customerAccountRepository
) : IRequestHandler<UnlinkCustomerAccountExternalAccountCommand, Result>
{
    /// <inheritdoc />
    public async Task<Result> Handle(
        UnlinkCustomerAccountExternalAccountCommand request,
        CancellationToken ct
    )
    {
        var login = await externalLoginRepo.GetByIdAsync(request.ExternalLoginId, ct);
        if (login is null || login.CustomerAccountId != request.CustomerAccountId)
            return Error.NotFound("External login not found or does not belong to you");

        var customerAccount = await customerAccountRepository.GetByIdAsync(request.CustomerAccountId, ct);
        if (customerAccount is null)
            return Error.NotFound("Customer account not found");

        var hasPassword = !string.IsNullOrWhiteSpace(customerAccount.PasswordHash);
        var hasPhoneOtp = customerAccount.IsPhoneVerified && !string.IsNullOrWhiteSpace(customerAccount.PhoneNumber);
        var linkCount = await externalLoginRepo.CountByCustomerAccountIdAsync(
            request.CustomerAccountId,
            ct
        );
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
