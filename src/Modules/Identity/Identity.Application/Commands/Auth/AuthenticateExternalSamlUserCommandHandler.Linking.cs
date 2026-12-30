using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Services;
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
    /// Sudo-gated account linking: attaches the asserted identity to the user recorded in the verified server-side ticket.
    /// Issues no tokens.
    /// </summary>
    private async Task<Result<SamlAuthResult>> LinkAsync(
        IdentityProviderEntity provider,
        AuthenticateExternalSamlUserCommand request,
        string? email,
        CancellationToken ct
    )
    {
        if (!provider.EnabledForOperationalUsers)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );
        }

        if (!request.LinkUserId.HasValue || request.LinkUserId.Value == Guid.Empty)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Validation(ErrorCodes.ValidationFailed, _l["sso.linkTargetUnavailable"])
            );
        }

        var userId = request.LinkUserId.Value;
        var operationalUser = await _userRepository.GetByIdIgnoreFiltersAsync(userId, ct);
        if (
            operationalUser is null
            || operationalUser.IsDeleted
            || !operationalUser.IsActive
            || !operationalUser.IsAccountActivated
            || operationalUser.TenantId != request.LinkTenantId
            || (provider.TenantId.HasValue && operationalUser.TenantId != provider.TenantId)
        )
        {
            return Result.Failure<SamlAuthResult>(
                Error.NotFound(ErrorCodes.NotFound, _l["sso.linkTargetUnavailable"])
            );
        }

        if (
            !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                provider.TenantId,
                operationalUser.TenantId,
                operationalUser.Tenant,
                _tenantRepository,
                ct,
                provider.Slug,
                _idpRepository
            )
        )
        {
            return Result.Failure<SamlAuthResult>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );
        }

        var targetTenantCode =
            await ExternalProviderTenantPolicy.ResolveTenantCodeAsync(
                operationalUser.TenantId,
                operationalUser.Tenant,
                _tenantRepository,
                ct
            ) ?? (operationalUser.TenantId == request.TargetTenantId ? request.TargetTenantCode : null);

        var linked = new SamlAuthResult(
            AccessToken: string.Empty,
            RefreshToken: string.Empty,
            Type: AccountPrincipalTypes.User,
            SubscriptionStatus: null,
            GracePhase: null,
            EditionName: null,
            Linked: true,
            Email: email,
            ProviderName: provider.Slug,
            ProviderKey: request.Subject,
            IdentityProviderId: _idEncryption?.Encrypt(provider.Id),
            ReturnOrigin: request.ReturnOrigin,
            ReturnPath: request.ReturnPath,
            TargetTenantId: operationalUser.TenantId,
            TargetTenantCode: targetTenantCode,
            ExpectedLinkUserId: operationalUser.Id,
            DeferExternalLinkCommit: request.DeferLinkCommit,
            RawIdentityProviderId: provider.Id,
            DisplayName: string.IsNullOrWhiteSpace(request.Name) ? null : request.Name
        );

        // The external subject must not already belong to another account (including legacy slug/name rows).
        var bySubject = await _externalLoginRepository.ListByIdentityProviderAndKeyAsync(
            provider.Id,
            request.Subject,
            ct
        );
        if (bySubject.Any(l => l.UserId != userId))
        {
            return Result.Failure<SamlAuthResult>(
                Error.Conflict("SSO_IDENTITY_LINKED_ELSEWHERE", _l["sso.identityLinkedElsewhere"])
            );
        }

        var legacyBySubject = await FindLegacyLoginsAsync(provider, request.Subject, ct);
        if (legacyBySubject.Any(l => l.UserId != userId))
        {
            return Result.Failure<SamlAuthResult>(
                Error.Conflict("SSO_IDENTITY_LINKED_ELSEWHERE", _l["sso.identityLinkedElsewhere"])
            );
        }

        // The user must not already hold a DIFFERENT subject for this provider.
        var existingForUser = await FindUserLoginAsync(userId, provider, ct);
        if (existingForUser is not null)
        {
            if (
                string.Equals(
                    existingForUser.ProviderKey,
                    request.Subject,
                    StringComparison.Ordinal
                )
            )
                return linked with { DeferExternalLinkCommit = false }; // idempotent

            return Result.Failure<SamlAuthResult>(
                Error.Conflict("SSO_SUBJECT_MISMATCH", _l["sso.subjectMismatch"])
            );
        }

        if (!request.DeferLinkCommit)
        {
            await _externalLoginRepository.AddAsync(
                NewExternalLogin(provider, request, email, userId: userId, customerAccountId: null),
                ct
            );
            await _unitOfWork.SaveChangesAsync(ct);
        }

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

            if (row.UserId is { } userId)
            {
                var operationalUser = await _userRepository.GetByIdIgnoreFiltersAsync(userId, ct);
                if (operationalUser is not null && operationalUser.TenantId == provider.TenantId)
                    return row;
            }
            else if (row.CustomerAccountId is { } customerAccountId)
            {
                var customerAccount = await _customerAccountRepository.GetByIdAsync(
                    customerAccountId,
                    ct
                );
                if (customerAccount is not null && customerAccount.TenantId == provider.TenantId.Value)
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

    private async Task<ExternalLogin?> FindCustomerAccountLoginAsync(
        Guid customerAccountId,
        IdentityProviderEntity provider,
        CancellationToken ct
    )
    {
        var login = await _externalLoginRepository.GetByCustomerAccountAndIdentityProviderAsync(
            customerAccountId,
            provider.Id,
            provider.Slug,
            ct
        );
        if (login is null && !string.Equals(provider.Name, provider.Slug, StringComparison.Ordinal))
        {
            login = await _externalLoginRepository.GetByCustomerAccountAndIdentityProviderAsync(
                customerAccountId,
                provider.Id,
                provider.Name,
                ct
            );
        }

        return login;
    }
}
