using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handles linking an external identity provider account to an Admin account.
/// </summary>
public sealed class LinkAdminExternalAccountCommandHandler(
    IExternalLoginRepository externalLoginRepo,
    IIdentityProviderRepository idpRepo,
    IIdentityUnitOfWork unitOfWork,
    IAdminRepository? adminRepo = null
) : IRequestHandler<LinkAdminExternalAccountCommand, Result<LinkedExternalLoginDto>>
{
    /// <summary>
    /// Handles linking an external login provider to the current admin account.
    /// </summary>
    public async Task<Result<LinkedExternalLoginDto>> Handle(
        LinkAdminExternalAccountCommand request,
        CancellationToken ct
    )
    {
        var idp = await idpRepo.GetByIdAsync(request.IdentityProviderId, ct);
        if (idp is null)
            return Error.Validation("Identity provider not found");

        if (!idp.EnabledForAdmins)
            return Error.Validation("This identity provider is not enabled for admin accounts");

        if (idp.TenantId.HasValue && adminRepo is not null)
        {
            var admin =
                await adminRepo.GetByIdAsync(request.AdminId, ct)
                ?? await adminRepo.GetByIdIgnoreFiltersAsync(request.AdminId, ct);
            if (admin is null)
                return Error.NotFound("Admin not found");

            if (admin.TenantId != idp.TenantId.Value)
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
            if (existing.AdminId == request.AdminId)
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
            AdminId = request.AdminId,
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
