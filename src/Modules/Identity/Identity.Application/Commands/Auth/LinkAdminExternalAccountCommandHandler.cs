using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Services;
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
    IAdminRepository? adminRepo = null,
    ITenantRepository? tenantRepository = null,
    IRlsElevationScope? rlsElevation = null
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
        // IdentityProvider is HybridStrict; elevate only the read-only provider lookup so
        // tenant admins can link inherited platform-global providers (TenantId == null).
        // Tenant ownership and ExternalProviderTenantPolicy checks immediately follow.
        Identity.Domain.Entities.IdentityProvider? idp;
        using (
            rlsElevation?.Begin(
                RlsElevationReason.IdentityResolution,
                "LinkAdminExternalAccount.LookupProvider"
            )
        )
        {
            idp = await idpRepo.GetByIdAsync(request.IdentityProviderId, ct);
        }
        if (idp is null)
            return Error.Validation("Identity provider not found");

        if (!idp.EnabledForAdmins)
            return Error.Validation("This identity provider is not enabled for admin accounts");

        if (adminRepo is not null)
        {
            var admin = await adminRepo.GetByIdAsync(request.AdminId, ct)
                ?? await adminRepo.GetByIdIgnoreFiltersAsync(request.AdminId, ct);
            if (idp.TenantId.HasValue)
            {
                if (admin is null)
                    return Error.NotFound("Admin not found");

                if (admin.TenantId != idp.TenantId.Value)
                    return Error.Forbidden(
                        "Cannot link an identity provider belonging to another tenant"
                    );
            }
            else if (
                admin is not null
                && !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                    providerTenantId: null,
                    admin.TenantId,
                    admin.Tenant,
                    tenantRepository,
                    ct,
                    idp.Slug,
                    idpRepo
                )
            )
            {
                return Error.Forbidden(
                    "Global identity providers are disabled for this workspace."
                );
            }
        }

        var byIdp = await externalLoginRepo.ListByIdentityProviderAndKeyAsync(
            request.IdentityProviderId,
            request.ProviderKey,
            ct
        );
        var existing = byIdp.FirstOrDefault();
        if (existing is null)
        {
            var legacyMatch = await externalLoginRepo.GetByProviderAsync(
                request.ProviderName,
                request.ProviderKey,
                ct
            );
            if (
                legacyMatch is not null
                && (
                    legacyMatch.IdentityProviderId is null
                    || legacyMatch.IdentityProviderId == request.IdentityProviderId
                )
            )
            {
                existing = legacyMatch;
            }
        }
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
