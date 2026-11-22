using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;
using IdentityProviderEntity = Identity.Domain.Entities.IdentityProvider;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Account-linking and identity-provider-scoped external-login lookup helpers for
/// <see cref="AuthenticateExternalSamlUserCommandHandler"/>.
/// </summary>
public sealed partial class AuthenticateExternalSamlUserCommandHandler
{
    /// <summary>
    /// Sudo-gated account linking: attaches the asserted identity to the admin recorded in the verified server-side ticket.
    /// Issues no tokens.
    /// </summary>
    private async Task<Result<SamlAuthResult>> LinkAsync(
        IdentityProviderEntity provider,
        AuthenticateExternalSamlUserCommand request,
        string? email,
        CancellationToken ct
    )
    {
        if (!provider.EnabledForAdmins)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );
        }

        if (!request.LinkAdminId.HasValue || request.LinkAdminId.Value == Guid.Empty)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["sso.linkTargetUnavailable"])
            );
        }

        var adminId = request.LinkAdminId.Value;
        var admin = await _adminRepository.GetByIdIgnoreFiltersAsync(adminId, ct);
        if (
            admin is null
            || admin.IsDeleted
            || !admin.IsActive
            || !admin.IsAccountActivated
            || admin.TenantId != request.LinkTenantId
            || (provider.TenantId.HasValue && admin.TenantId != provider.TenantId)
        )
        {
            return Result.Failure<SamlAuthResult>(
                Error.NotFound(ErrorCodes.NotFound, _l["sso.linkTargetUnavailable"])
            );
        }

        var linked = new SamlAuthResult(
            AccessToken: string.Empty,
            RefreshToken: string.Empty,
            Type: "admin",
            SubscriptionStatus: null,
            GracePhase: null,
            EditionName: null,
            Linked: true
        );

        // The external subject must not already belong to another account (including legacy slug/name rows).
        var bySubject = await _externalLoginRepository.ListByIdentityProviderAndKeyAsync(
            provider.Id,
            request.Subject,
            ct
        );
        if (bySubject.Any(l => l.AdminId != adminId))
        {
            return Result.Failure<SamlAuthResult>(
                Error.Conflict("SSO_IDENTITY_LINKED_ELSEWHERE", _l["sso.identityLinkedElsewhere"])
            );
        }

        var legacyBySubject = await FindLegacyLoginsAsync(provider, request.Subject, ct);
        if (legacyBySubject.Any(l => l.AdminId != adminId))
        {
            return Result.Failure<SamlAuthResult>(
                Error.Conflict("SSO_IDENTITY_LINKED_ELSEWHERE", _l["sso.identityLinkedElsewhere"])
            );
        }

        // The admin must not already hold a DIFFERENT subject for this provider.
        var existingForAdmin = await FindAdminLoginAsync(adminId, provider, ct);
        if (existingForAdmin is not null)
        {
            if (
                string.Equals(
                    existingForAdmin.ProviderKey,
                    request.Subject,
                    StringComparison.Ordinal
                )
            )
                return linked; // idempotent

            return Result.Failure<SamlAuthResult>(
                Error.Conflict("SSO_SUBJECT_MISMATCH", _l["sso.subjectMismatch"])
            );
        }

        await _externalLoginRepository.AddAsync(
            NewExternalLogin(provider, request, email, adminId: adminId, userId: null),
            ct
        );
        await _unitOfWork.SaveChangesAsync(ct);

        return linked;
    }

    private async Task<ExternalLogin?> FindExistingLoginAsync(
        IdentityProviderEntity provider,
        string subject,
        CancellationToken ct
    )
    {
        var byIdp = await _externalLoginRepository.ListByIdentityProviderAndKeyAsync(
            provider.Id,
            subject,
            ct
        );
        if (byIdp.Count > 0)
            return byIdp[0];

        var legacy = await FindLegacyLoginsAsync(provider, subject, ct);
        foreach (var row in legacy)
        {
            if (provider.TenantId is null)
                return row;

            if (row.AdminId is { } adminId)
            {
                var admin = await _adminRepository.GetByIdIgnoreFiltersAsync(adminId, ct);
                if (admin is not null && admin.TenantId == provider.TenantId)
                    return row;
            }
            else if (row.UserId is { } userId)
            {
                var user = await _userRepository.GetByIdAsync(userId, ct);
                if (user is not null && user.TenantId == provider.TenantId.Value)
                    return row;
            }
        }

        return null;
    }

    private async Task<List<ExternalLogin>> FindLegacyLoginsAsync(
        IdentityProviderEntity provider,
        string subject,
        CancellationToken ct
    )
    {
        var rows = (
            await _externalLoginRepository.ListLegacyBySlugAndKeyAsync(provider.Slug, subject, ct)
        ).ToList();

        if (
            rows.Count == 0
            && !string.Equals(provider.Name, provider.Slug, StringComparison.Ordinal)
        )
        {
            rows.AddRange(
                await _externalLoginRepository.ListLegacyBySlugAndKeyAsync(
                    provider.Name,
                    subject,
                    ct
                )
            );
        }

        return rows;
    }

    private async Task<ExternalLogin?> FindAdminLoginAsync(
        Guid adminId,
        IdentityProviderEntity provider,
        CancellationToken ct
    )
    {
        var login = await _externalLoginRepository.GetByAdminAndIdentityProviderAsync(
            adminId,
            provider.Id,
            provider.Slug,
            ct
        );
        if (login is null && !string.Equals(provider.Name, provider.Slug, StringComparison.Ordinal))
        {
            login = await _externalLoginRepository.GetByAdminAndIdentityProviderAsync(
                adminId,
                provider.Id,
                provider.Name,
                ct
            );
        }

        return login;
    }

    private async Task<ExternalLogin?> FindUserLoginAsync(
        Guid userId,
        IdentityProviderEntity provider,
        CancellationToken ct
    )
    {
        var login = await _externalLoginRepository.GetByUserAndIdentityProviderAsync(
            userId,
            provider.Id,
            provider.Slug,
            ct
        );
        if (login is null && !string.Equals(provider.Name, provider.Slug, StringComparison.Ordinal))
        {
            login = await _externalLoginRepository.GetByUserAndIdentityProviderAsync(
                userId,
                provider.Id,
                provider.Name,
                ct
            );
        }

        return login;
    }

    private static ExternalLogin NewExternalLogin(
        IdentityProviderEntity provider,
        AuthenticateExternalSamlUserCommand request,
        string? email,
        Guid? adminId,
        Guid? userId
    )
    {
        var now = DateTime.UtcNow;
        return new ExternalLogin
        {
            Id = Guid.NewGuid(),
            ProviderName = provider.Slug,
            IdentityProviderId = provider.Id,
            ProviderKey = request.Subject,
            Email = email,
            DisplayName = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name,
            // Mutually exclusive: an external login belongs to an Admin OR a User, never both.
            AdminId = adminId,
            UserId = userId,
            LinkedAt = now,
            LastUsedAt = now,
        };
    }

    private Result<SamlAuthResult> NoLinkedAccount() =>
        Result.Failure<SamlAuthResult>(
            Error.Unauthorized("NO_LINKED_ACCOUNT", _l["sso.noLinkedAccount"])
        );

    /// <summary>Trims the asserted e-mail and returns <c>null</c> when it is not a plausible e-mail address.</summary>
    private static string? NormalizeEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return null;

        var trimmed = email.Trim();
        var at = trimmed.IndexOf('@');
        return at > 0 && at < trimmed.Length - 1 && trimmed.IndexOf('@', at + 1) < 0
            ? trimmed
            : null;
    }
}
