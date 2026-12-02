using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using AdminEntity = Identity.Domain.Entities.Admin;
using IdentityProviderEntity = Identity.Domain.Entities.IdentityProvider;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Global SAML (<c>TenantId == null</c>) cross-tenant verified-domain trust evaluation for
/// <see cref="AuthenticateExternalSamlUserCommandHandler"/> (<c>SEC-SAML-01</c>).
/// </summary>
public sealed partial class AuthenticateExternalSamlUserCommandHandler
{
    private sealed record GlobalSamlResolution(
        bool Handled,
        Result<SamlAuthResult>? ImmediateResult = null,
        Guid? AdminId = null,
        ExternalLogin? MatchedLogin = null,
        bool NeedsLink = false
    );

    private async Task<GlobalSamlResolution> ResolveGlobalSamlAsync(
        IdentityProviderEntity provider,
        AuthenticateExternalSamlUserCommand request,
        string email,
        ExternalLogin? matchedLogin,
        CancellationToken ct
    )
    {
        if (
            matchedLogin is not null
            && provider.EnabledForAdmins
            && _cache is not null
            && _idEncryption is not null
        )
        {
            var prelinked = await _externalLoginRepository.ListByIdentityProviderAndKeyAsync(
                provider.Id,
                request.Subject,
                ct
            );
            var adminIds = prelinked
                .Where(r => r.AdminId.HasValue)
                .Select(r => r.AdminId!.Value)
                .Distinct()
                .ToList();

            if (adminIds.Count > 1)
            {
                var admins = await _adminRepository.GetByIdsWithTenantAsync(adminIds, ct);
                var active = await FilterAllowedWorkspaceAdminsAsync(
                    admins,
                    provider.TenantId,
                    provider.Slug,
                    request.TargetTenantId,
                    ct
                );
                if (active.Count == 1)
                {
                    var chosen = active[0];
                    var chosenLogin = prelinked.First(r => r.AdminId == chosen.Id);
                    return new GlobalSamlResolution(
                        true,
                        AdminId: chosen.Id,
                        MatchedLogin: chosenLogin
                    );
                }

                if (active.Count > 1)
                {
                    var selection = await CreateSamlWorkspaceSelectionResultAsync(
                        active,
                        provider,
                        request,
                        email,
                        allowVerifiedDomainAutoLink: false,
                        ct
                    );
                    return new GlobalSamlResolution(true, ImmediateResult: selection);
                }

                if (admins.Any(a => a.IsActive && a.IsAccountActivated && !a.IsDeleted))
                {
                    return new GlobalSamlResolution(
                        true,
                        ImmediateResult: Result.Failure<SamlAuthResult>(
                            Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                        )
                    );
                }
            }

            return new GlobalSamlResolution(false);
        }

        if (matchedLogin is not null || !provider.EnabledForAdmins)
            return new GlobalSamlResolution(false);

        if (request.TargetTenantId.HasValue)
        {
            var scopedAdmin = await _adminRepository.GetByEmailAsync(
                email,
                request.TargetTenantId.Value,
                ct
            );
            if (scopedAdmin is null)
                return new GlobalSamlResolution(false);

            return await EvaluateCandidateAsync(provider, request, email, scopedAdmin, ct);
        }

        var crossTenant = await _adminRepository.FindByEmailAcrossTenantsAsync(email, ct);
        if (crossTenant.Count == 0)
        {
            // Fallback preserves platform-admin lookups when FindByEmailAcrossTenantsAsync is unstubbed.
            var platformAdmin = await _adminRepository.GetByEmailAsync(email, null, ct);
            if (platformAdmin is null)
                return new GlobalSamlResolution(false);

            return await EvaluateCandidateAsync(provider, request, email, platformAdmin, ct);
        }

        var trusted = new List<(AdminEntity Admin, ExternalLogin? Login, bool NeedsLink)>();
        var sawSubjectMismatch = false;

        foreach (var candidate in crossTenant.Where(a => !a.IsDeleted))
        {
            var existing = await FindAdminLoginAsync(candidate.Id, provider, ct);
            if (
                existing is not null
                && !string.Equals(existing.ProviderKey, request.Subject, StringComparison.Ordinal)
            )
            {
                sawSubjectMismatch = true;
                continue;
            }

            if (existing is not null)
            {
                trusted.Add((candidate, existing, false));
                continue;
            }

            if (await IsTrustedForUnlinkedGlobalAutoLinkAsync(provider, candidate, email, ct))
                trusted.Add((candidate, null, true));
        }

        if (trusted.Count == 0)
        {
            return sawSubjectMismatch
                ? new GlobalSamlResolution(
                    true,
                    ImmediateResult: Result.Failure<SamlAuthResult>(
                        Error.Unauthorized("SSO_SUBJECT_MISMATCH", _l["sso.subjectMismatch"])
                    )
                )
                : new GlobalSamlResolution(false);
        }

        if (trusted.Count == 1)
        {
            var single = trusted[0];
            return new GlobalSamlResolution(
                true,
                AdminId: single.Admin.Id,
                MatchedLogin: single.Login,
                NeedsLink: single.NeedsLink
            );
        }

        var activeMulti = await FilterAllowedWorkspaceAdminsAsync(
            trusted.Select(t => t.Admin),
            provider.TenantId,
            provider.Slug,
            targetTenantId: null,
            ct
        );
        if (activeMulti.Count == 0)
        {
            return new GlobalSamlResolution(
                true,
                ImmediateResult: Result.Failure<SamlAuthResult>(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
                )
            );
        }

        if (activeMulti.Count == 1)
        {
            var chosen = trusted.First(t => t.Admin.Id == activeMulti[0].Id);
            return new GlobalSamlResolution(
                true,
                AdminId: chosen.Admin.Id,
                MatchedLogin: chosen.Login,
                NeedsLink: chosen.NeedsLink
            );
        }

        var multiResult = await CreateSamlWorkspaceSelectionResultAsync(
            activeMulti,
            provider,
            request,
            email,
            allowVerifiedDomainAutoLink: trusted.Any(t => t.NeedsLink),
            ct
        );
        return new GlobalSamlResolution(true, ImmediateResult: multiResult);
    }

    private async Task<GlobalSamlResolution> EvaluateCandidateAsync(
        IdentityProviderEntity provider,
        AuthenticateExternalSamlUserCommand request,
        string email,
        AdminEntity candidate,
        CancellationToken ct
    )
    {
        if (
            !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                provider.TenantId,
                candidate.TenantId,
                candidate.Tenant,
                _tenantRepository,
                ct,
                provider.Slug,
                _idpRepository
            )
        )
        {
            return new GlobalSamlResolution(
                true,
                ImmediateResult: Result.Failure<SamlAuthResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                )
            );
        }

        var existing = await FindAdminLoginAsync(candidate.Id, provider, ct);
        if (
            existing is not null
            && !string.Equals(existing.ProviderKey, request.Subject, StringComparison.Ordinal)
        )
        {
            return new GlobalSamlResolution(
                true,
                ImmediateResult: Result.Failure<SamlAuthResult>(
                    Error.Unauthorized("SSO_SUBJECT_MISMATCH", _l["sso.subjectMismatch"])
                )
            );
        }

        if (
            existing is null
            && !await IsTrustedForUnlinkedGlobalAutoLinkAsync(provider, candidate, email, ct)
        )
            return new GlobalSamlResolution(false);

        return new GlobalSamlResolution(
            true,
            AdminId: candidate.Id,
            MatchedLogin: existing,
            NeedsLink: existing is null
        );
    }

    private async Task<bool> IsTrustedForUnlinkedGlobalAutoLinkAsync(
        IdentityProviderEntity provider,
        AdminEntity candidate,
        string email,
        CancellationToken ct
    )
    {
        if (candidate.TenantId is null)
            return true;

        if (
            !await ExternalProviderTenantPolicy.IsProviderAllowedForPrincipalAsync(
                providerTenantId: provider.TenantId,
                candidate.TenantId,
                candidate.Tenant,
                _tenantRepository,
                ct,
                provider.Slug,
                _idpRepository
            )
        )
        {
            return false;
        }

        return await ExternalProviderTenantPolicy.IsEmailDomainVerifiedForTenantAsync(
            _tenantDomainRepository,
            candidate.TenantId,
            email,
            ct
        );
    }
}
