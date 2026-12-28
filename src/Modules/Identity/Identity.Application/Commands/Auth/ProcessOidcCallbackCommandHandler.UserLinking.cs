using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Operational user and customer account external login auto-linking helpers for <see cref="ProcessOidcCallbackCommandHandler"/>.
/// </summary>
public sealed partial class ProcessOidcCallbackCommandHandler
{
    private async Task<Error?> EnsureUserExternalLoginsAsync(
        List<Identity.Domain.Entities.User> users,
        OidcUserInfo userInfo,
        CancellationToken ct
    )
    {
        var pending = new List<Identity.Domain.Entities.User>();
        foreach (var user in users)
        {
            var existing = await _externalLoginRepository.GetByUserAndIdentityProviderAsync(
                user.Id,
                userInfo.IdentityProviderId,
                userInfo.ProviderName,
                ct
            );
            if (existing is null)
            {
                pending.Add(user);
                continue;
            }

            if (!string.Equals(existing.ProviderKey, userInfo.Subject, StringComparison.Ordinal))
                return Error.Validation("SSO_SUBJECT_MISMATCH", _l["sso.subjectMismatch"]);
        }

        if (pending.Count == 0)
            return null;

        var now = DateTime.UtcNow;
        foreach (var user in pending)
        {
            await _externalLoginRepository.AddAsync(
                new ExternalLogin
                {
                    UserId = user.Id,
                    ProviderName = userInfo.ProviderName,
                    IdentityProviderId = userInfo.IdentityProviderId,
                    ProviderKey = userInfo.Subject,
                    Email = userInfo.Email,
                    DisplayName = userInfo.Name,
                    LinkedAt = now,
                    LastUsedAt = now,
                },
                ct
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return null;
    }

    private async Task<LinkAttempt> FindOrAutoLinkCustomerAccountAsync(
        OidcUserInfo userInfo,
        CancellationToken ct
    )
    {
        var email = userInfo.Email;
        if (string.IsNullOrEmpty(email))
            return default;

        var (existingCustomerAccount, failure) =
            await ExternalProviderTenantPolicy.ResolveCustomerAccountForAutoLinkAsync(
                _customerAccountRepository,
                _tenantRepository,
                email,
                userInfo.TenantId,
                userInfo.TargetTenantId,
                _l["auth.forbidden"],
                ct,
                userInfo.ProviderName,
                _idpRepository
            );
        if (failure is not null)
            return new LinkAttempt(null, failure);
        if (existingCustomerAccount is null)
            return default;

        var existing = await _externalLoginRepository.GetByCustomerAccountAndIdentityProviderAsync(
            existingCustomerAccount.Id,
            userInfo.IdentityProviderId,
            userInfo.ProviderName,
            ct
        );
        if (existing is not null)
        {
            return string.Equals(existing.ProviderKey, userInfo.Subject, StringComparison.Ordinal)
                ? new LinkAttempt(existing, null)
                : new LinkAttempt(
                    null,
                    Error.Validation("SSO_SUBJECT_MISMATCH", _l["sso.subjectMismatch"])
                );
        }

        var link = new ExternalLogin
        {
            CustomerAccountId = existingCustomerAccount.Id,
            ProviderName = userInfo.ProviderName,
            IdentityProviderId = userInfo.IdentityProviderId,
            ProviderKey = userInfo.Subject,
            Email = userInfo.Email,
            DisplayName = userInfo.Name,
            LinkedAt = DateTime.UtcNow,
            LastUsedAt = DateTime.UtcNow,
        };
        await _externalLoginRepository.AddAsync(link, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        return new LinkAttempt(link, null);
    }
}
