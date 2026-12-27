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
/// Links an external identity to a customer account.
/// </summary>
public sealed class LinkCustomerAccountExternalAccountCommandHandler(
    IExternalLoginRepository externalLoginRepo,
    IIdentityProviderRepository idpRepo,
    IIdentityUnitOfWork unitOfWork,
    ICustomerAccountRepository? customerAccountRepository = null,
    ITenantRepository? tenantRepository = null,
    IRlsElevationScope? rlsElevation = null
) : IRequestHandler<LinkCustomerAccountExternalAccountCommand, Result<LinkedExternalLoginDto>>
{
    /// <summary>
    /// Handles linking an external login provider to the specified customer account.
    /// </summary>
    public async Task<Result<LinkedExternalLoginDto>> Handle(
        LinkCustomerAccountExternalAccountCommand request,
        CancellationToken ct
    )
    {
        // IdentityProvider is HybridStrict; elevate only the read-only provider lookup so
        // tenant customer accounts can link inherited platform-global providers (TenantId == null).
        // Tenant ownership and ExternalProviderTenantPolicy checks immediately follow.
        Identity.Domain.Entities.IdentityProvider? idp;
        using (
            rlsElevation?.Begin(
                RlsElevationReason.IdentityResolution,
                "LinkUserExternalAccount.LookupProvider"
            )
        )
        {
            idp = await idpRepo.GetByIdAsync(request.IdentityProviderId, ct);
        }
        if (idp is null)
            return Error.Validation("Identity provider not found");

        if (!idp.EnabledForCustomerAccounts)
            return Error.Validation("This identity provider is not enabled for customer accounts");

        if (customerAccountRepository is not null)
        {
            var customerAccount = await customerAccountRepository.GetByIdTrackedWithTenantAsync(
                request.CustomerAccountId,
                ct
            ) ?? await customerAccountRepository.GetByIdAsync(request.CustomerAccountId, ct);
            if (idp.TenantId.HasValue)
            {
                if (customerAccount is null)
                    return Error.NotFound("Customer account not found");

                if (customerAccount.TenantId != idp.TenantId.Value)
                    return Error.Forbidden(
                        "Cannot link an identity provider belonging to another tenant"
                    );
            }
            else if (
                customerAccount is not null
                && !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                    providerTenantId: null,
                    customerAccount.TenantId,
                    customerAccount.Tenant,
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
            if (existing.CustomerAccountId == request.CustomerAccountId)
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
            CustomerAccountId = request.CustomerAccountId,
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
