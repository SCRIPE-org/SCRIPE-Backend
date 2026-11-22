using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handles linking an external identity provider account to a User account.
/// </summary>
public sealed class LinkUserExternalAccountCommandHandler(
    IExternalLoginRepository externalLoginRepo,
    IIdentityProviderRepository idpRepo,
    IIdentityUnitOfWork unitOfWork,
    IUserRepository? userRepo = null
) : IRequestHandler<LinkUserExternalAccountCommand, Result<LinkedExternalLoginDto>>
{
    /// <summary>
    /// Handles linking an external login provider to the specified user account.
    /// </summary>
    public async Task<Result<LinkedExternalLoginDto>> Handle(
        LinkUserExternalAccountCommand request,
        CancellationToken ct
    )
    {
        var idp = await idpRepo.GetByIdAsync(request.IdentityProviderId, ct);
        if (idp is null)
            return Error.Validation("Identity provider not found");

        if (!idp.EnabledForUsers)
            return Error.Validation("This identity provider is not enabled for user accounts");

        if (idp.TenantId.HasValue && userRepo is not null)
        {
            var user = await userRepo.GetByIdAsync(request.UserId, ct);
            if (user is null)
                return Error.NotFound("User not found");

            if (user.TenantId != idp.TenantId.Value)
                return Error.Forbidden(
                    "Cannot link an identity provider belonging to another tenant"
                );
        }

        var existing = await externalLoginRepo.GetByProviderAsync(
            request.ProviderName,
            request.ProviderKey,
            ct
        );
        if (existing is not null)
        {
            if (existing.UserId == request.UserId)
            {
                if (
                    !string.IsNullOrWhiteSpace(request.IdempotencyKey)
                    && existing.IdentityProviderId == request.IdentityProviderId
                )
                {
                    return Result.Replay(
                        new LinkedExternalLoginDto(
                            existing.Id,
                            existing.ProviderName,
                            existing.Email
                        )
                    );
                }

                return Error.Conflict("This external identity is already linked to your account");
            }

            return Error.Conflict("This external identity is already linked to another account");
        }

        var externalLogin = new ExternalLogin
        {
            ProviderName = request.ProviderName,
            ProviderKey = request.ProviderKey,
            Email = request.Email,
            DisplayName = request.DisplayName,
            UserId = request.UserId,
            IdentityProviderId = request.IdentityProviderId,
            LinkedAt = DateTime.UtcNow,
        };

        await externalLoginRepo.AddAsync(externalLogin, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success(
            new LinkedExternalLoginDto(
                externalLogin.Id,
                externalLogin.ProviderName,
                externalLogin.Email
            )
        );
    }
}
