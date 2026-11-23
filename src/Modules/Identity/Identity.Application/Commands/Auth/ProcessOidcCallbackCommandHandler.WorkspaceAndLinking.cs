using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Subject-based account lookup, subject-swap protection, and verified-email auto-linking for
/// <see cref="ProcessOidcCallbackCommandHandler"/>.
/// </summary>
public sealed partial class ProcessOidcCallbackCommandHandler
{
    private readonly record struct LinkAttempt(ExternalLogin? Login, Error? Failure);

    private async Task<List<ExternalLogin>> FindLinkedLoginsAsync(
        OidcUserInfo userInfo,
        CancellationToken ct
    )
    {
        var rows = (
            await _externalLoginRepository.ListByIdentityProviderAndKeyAsync(
                userInfo.IdentityProviderId,
                userInfo.Subject,
                ct
            )
        ).ToList();
        if (rows.Count > 0)
            return rows;

        // Legacy rows were stored without IdentityProviderId. A slug is only unique per tenant, so a legacy match
        // must additionally belong to the tenant scope of the provider that just authenticated the user.
        var legacy = await _externalLoginRepository.ListLegacyBySlugAndKeyAsync(
            userInfo.ProviderName,
            userInfo.Subject,
            ct
        );
        var scoped = new List<ExternalLogin>();
        foreach (var row in legacy)
        {
            if (userInfo.TenantId is null)
            {
                scoped.Add(row);
                continue;
            }

            if (row.AdminId is { } adminId)
            {
                var admin = await _adminRepository.GetByIdIgnoreFiltersAsync(adminId, ct);
                if (admin is not null && admin.TenantId == userInfo.TenantId)
                    scoped.Add(row);
            }
            else if (row.UserId is { } userId)
            {
                var user = await _userRepository.GetByIdAsync(userId, ct);
                if (user is not null && user.TenantId == userInfo.TenantId.Value)
                    scoped.Add(row);
            }
        }

        return scoped;
    }

    private async Task<Result<OidcAuthResult>> SignInExistingLoginsAsync(
        List<ExternalLogin> rows,
        OidcUserInfo userInfo,
        ProcessOidcCallbackCommand request,
        CancellationToken ct
    )
    {
        var now = DateTime.UtcNow;
        foreach (var row in rows)
            await _externalLoginRepository.MarkUsedAsync(
                row.Id,
                userInfo.IdentityProviderId,
                now,
                ct
            );

        var adminIds = rows.Where(r => r.AdminId.HasValue)
            .Select(r => r.AdminId!.Value)
            .Distinct()
            .ToList();
        var userRow = rows.FirstOrDefault(r => r.UserId.HasValue);

        if (adminIds.Count > 0)
        {
            if (!userInfo.EnabledForAdmins)
            {
                if (userRow?.UserId is { } fallbackUserId && userInfo.EnabledForUsers)
                {
                    return await IssueUserTokensAsync(
                        fallbackUserId,
                        userInfo,
                        request.StaySignedIn,
                        request.IpAddress,
                        ct
                    );
                }

                return Result.Failure<OidcAuthResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                );
            }

            var admins = await _adminRepository.GetByIdsWithTenantAsync(adminIds, ct);
            var active = admins
                .Where(a =>
                    a.IsActive
                    && a.IsAccountActivated
                    && !a.IsDeleted
                    && (!userInfo.TargetTenantId.HasValue || a.TenantId == userInfo.TargetTenantId.Value)
                    && (
                        a.Tenant == null
                        || (a.Tenant.IsActive && !a.Tenant.IsSuspended && !a.Tenant.IsDeleted)
                    )
                )
                .ToList();
            if (active.Count == 0)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Validation(ErrorCodes.ValidationFailed, _l["auth.accountDeactivated"])
                );
            }

            if (active.Count > 1)
            {
                return await CreateWorkspaceSelectionResultAsync(
                    active,
                    userInfo,
                    request.ProviderId,
                    request.StaySignedIn,
                    ct
                );
            }

            return await CompleteAdminLoginAsync(
                active[0].Id,
                userInfo,
                request.StaySignedIn,
                request.IpAddress,
                ct
            );
        }

        if (userRow?.UserId is { } userId)
        {
            if (!userInfo.EnabledForUsers)
            {
                return Result.Failure<OidcAuthResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                );
            }

            return await IssueUserTokensAsync(
                userId,
                userInfo,
                request.StaySignedIn,
                request.IpAddress,
                ct
            );
        }

        return Result.Failure<OidcAuthResult>(
            Error.Validation(ErrorCodes.ValidationFailed, _l["sso.invalidExternalLogin"])
        );
    }

    private async Task<List<Identity.Domain.Entities.Admin>> ResolveActiveAdminsAsync(
        OidcUserInfo userInfo,
        CancellationToken ct
    )
    {
        var email = userInfo.Email;
        if (string.IsNullOrEmpty(email))
            return [];

        // A tenant-registered provider may only ever resolve to accounts of its own tenant; only platform-managed
        // (system-wide) providers search across tenants (workspace picker).
        if (userInfo.TenantId.HasValue)
        {
            var scopedAdmin = await _adminRepository.GetByEmailAsync(email, userInfo.TenantId, ct);
            return scopedAdmin is { IsActive: true, IsAccountActivated: true } ? [scopedAdmin] : [];
        }

        var allMatchingAdmins = await _adminRepository.FindByEmailAcrossTenantsAsync(email, ct);
        return allMatchingAdmins
            .Where(a =>
                a.IsActive
                && a.IsAccountActivated
                && (!userInfo.TargetTenantId.HasValue || a.TenantId == userInfo.TargetTenantId.Value)
            )
            .ToList();
    }

    /// <summary>
    /// Creates the <c>(IdentityProviderId, ProviderKey)</c> link for every matched admin. Returns a failure when an
    /// admin already holds a link to this provider with a DIFFERENT subject: a changed <c>sub</c> must never silently
    /// re-bind an existing account (subject-swap takeover).
    /// </summary>
    private async Task<Error?> EnsureAdminExternalLoginsAsync(
        List<Identity.Domain.Entities.Admin> admins,
        OidcUserInfo userInfo,
        CancellationToken ct
    )
    {
        var pending = new List<Identity.Domain.Entities.Admin>();
        foreach (var admin in admins)
        {
            var existing = await _externalLoginRepository.GetByAdminAndIdentityProviderAsync(
                admin.Id,
                userInfo.IdentityProviderId,
                userInfo.ProviderName,
                ct
            );
            if (existing is null)
            {
                pending.Add(admin);
                continue;
            }

            if (!string.Equals(existing.ProviderKey, userInfo.Subject, StringComparison.Ordinal))
                return Error.Validation(ErrorCodes.ValidationFailed, _l["sso.subjectMismatch"]);
        }

        if (pending.Count == 0)
            return null;

        var now = DateTime.UtcNow;
        foreach (var admin in pending)
        {
            await _externalLoginRepository.AddAsync(
                new ExternalLogin
                {
                    AdminId = admin.Id,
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

    private async Task<LinkAttempt> FindOrAutoLinkUserAsync(
        OidcUserInfo userInfo,
        CancellationToken ct
    )
    {
        var email = userInfo.Email;
        if (string.IsNullOrEmpty(email))
            return default;

        var existingUser = await _userRepository.GetByEmailAsync(email, userInfo.TenantId, ct);
        if (existingUser is null)
            return default;

        var existing = await _externalLoginRepository.GetByUserAndIdentityProviderAsync(
            existingUser.Id,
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
                    Error.Validation(ErrorCodes.ValidationFailed, _l["sso.subjectMismatch"])
                );
        }

        var link = new ExternalLogin
        {
            UserId = existingUser.Id,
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
