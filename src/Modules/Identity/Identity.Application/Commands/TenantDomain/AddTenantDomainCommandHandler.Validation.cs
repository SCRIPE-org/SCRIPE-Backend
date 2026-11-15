using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Partial implementation of <see cref="AddTenantDomainCommandHandler"/>.
/// </summary>
public sealed partial class AddTenantDomainCommandHandler
{
    /// <summary>
    /// Normalizes the domain string, enforces format/platform guards, and checks active uniqueness.
    /// </summary>
    private async Task<Result<(string Domain, Identity.Domain.Entities.TenantDomain? ExistingDomain)>> ValidateDomainAsync(
        string rawDomain,
        CancellationToken ct
    )
    {
        // Domain input normalization (strip protocol, trailing slash/path, trailing dots)
        var domain = rawDomain.Trim().ToLowerInvariant();
        if (domain.StartsWith("https://"))
            domain = domain["https://".Length..];
        else if (domain.StartsWith("http://"))
            domain = domain["http://".Length..];

        var slashIndex = domain.IndexOf('/');
        if (slashIndex >= 0)
            domain = domain[..slashIndex];

        domain = domain.Trim().TrimEnd('.');

        // Domain format validation
        if (!Identity.Domain.Entities.TenantDomain.IsValidDomain(domain))
            return Error.Validation(ErrorCodes.ValidationFailed, _l["domain.invalidFormat"]);

        // Platform domain guard: custom domains cannot be or end with the platform domain
        var platformDomain = _tenancySettings.PlatformDomain?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(platformDomain))
        {
            if (
                domain.Equals(platformDomain, StringComparison.OrdinalIgnoreCase)
                || domain.EndsWith($".{platformDomain}", StringComparison.OrdinalIgnoreCase)
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["domain.platformDomainNotAllowed"]
                );
            }
        }

        // Uniqueness and soft-delete existence check
        if (await _domainRepo.DomainExistsAsync(domain, ct: ct))
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["domain.alreadyInUse", new { domain }]
            );

        var existingDomain = await _domainRepo.GetAnyByDomainAsync(domain, ct: ct);
        if (existingDomain != null && !existingDomain.IsDeleted)
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["domain.alreadyInUse", new { domain }]
            );


        return (domain, existingDomain);
    }

    /// <summary>
    /// Normalizes the optional redirect target and prevents self or circular redirects.
    /// </summary>
    private async Task<Result<(string? RedirectTo, int? RedirectStatusCode)>> ValidateRedirectAsync(
        string? rawRedirectTo,
        int? rawRedirectStatusCode,
        string domain,
        CancellationToken ct
    )
    {
        string? normalizedRedirectTo = null;
        int? redirectStatusCode = null;

        if (!string.IsNullOrWhiteSpace(rawRedirectTo))
        {
            var redirectTo = rawRedirectTo.Trim().ToLowerInvariant();
            if (redirectTo.StartsWith("https://"))
                redirectTo = redirectTo["https://".Length..];
            else if (redirectTo.StartsWith("http://"))
                redirectTo = redirectTo["http://".Length..];

            var rSlashIndex = redirectTo.IndexOf('/');
            if (rSlashIndex >= 0)
                redirectTo = redirectTo[..rSlashIndex];

            redirectTo = redirectTo.Trim().TrimEnd('.');

            if (redirectTo.Equals(domain, StringComparison.OrdinalIgnoreCase))
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["domain.cannotRedirectToSelf"]
                );

            if (!Identity.Domain.Entities.TenantDomain.IsValidDomain(redirectTo))
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["domain.invalidRedirectDomain"]
                );

            // Circular redirect guard: check if the target domain exists and already redirects back to this domain
            var existingTarget = await _domainRepo.GetByDomainAsync(redirectTo, ct: ct);
            if (
                existingTarget != null
                && !string.IsNullOrWhiteSpace(existingTarget.RedirectTo)
                && existingTarget.RedirectTo.Equals(domain, StringComparison.OrdinalIgnoreCase)
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["domain.circularRedirectDetected"]
                );
            }

            normalizedRedirectTo = redirectTo;
            redirectStatusCode =
                rawRedirectStatusCode.HasValue
                && Identity.Domain.Entities.TenantDomain.IsValidRedirectStatusCode(
                    rawRedirectStatusCode
                )
                    ? rawRedirectStatusCode.Value
                    : 308; // Default to 308 Permanent Redirect
        }

        return (normalizedRedirectTo, redirectStatusCode);
    }
}
