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
    private async Task<
        Result<(string Domain, Identity.Domain.Entities.TenantDomain? ExistingDomain)>
    > ValidateDomainAsync(string rawDomain, CancellationToken ct)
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

        // Platform and infrastructure host guard: reject platform domain, its subdomains,
        // CNAME target, and configured IdP/SAML/central-auth hostnames.
        if (IsReservedPlatformOrAuthHost(domain))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["domain.platformDomainNotAllowed"]
            );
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
    /// Normalizes the optional redirect target and enforces same-tenant ownership plus anti-loop guards.
    /// </summary>
    private async Task<Result<(string? RedirectTo, int? RedirectStatusCode)>> ValidateRedirectAsync(
        string? rawRedirectTo,
        int? rawRedirectStatusCode,
        string domain,
        Guid tenantId,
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

            // Same-tenant ownership guard (prevents open redirects and cross-tenant phishing redirects)
            var existingTarget = await _domainRepo.GetByDomainAsync(redirectTo, ct: ct);
            if (
                existingTarget is null
                || existingTarget.IsDeleted
                || !existingTarget.IsActive
                || existingTarget.TenantId != tenantId
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["domain.invalidRedirectDomain"]
                );
            }

            // Circular redirect guard
            if (
                !string.IsNullOrWhiteSpace(existingTarget.RedirectTo)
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

    private bool IsReservedPlatformOrAuthHost(string normalizedDomain)
    {
        var platformDomain = _tenancySettings
            .PlatformDomain?.Trim()
            .TrimEnd('.')
            .ToLowerInvariant();
        if (MatchesHostOrSubdomain(normalizedDomain, platformDomain))
            return true;

        var cnameTarget = _tenancySettings.CnameTarget?.Trim().TrimEnd('.').ToLowerInvariant();
        if (MatchesHostOrSubdomain(normalizedDomain, cnameTarget))
            return true;

        if (_configuration is null)
            return false;

        var configuredValues = new[]
        {
            _configuration["CentralFederation:CentralAuthHost"],
            _configuration["OpenIddict:Issuer"],
            _configuration["Saml:SpBaseUrl"],
        };

        foreach (var raw in configuredValues)
        {
            var host = ExtractHost(raw);
            if (MatchesHostOrSubdomain(normalizedDomain, host))
                return true;
        }

        return false;
    }

    private static string? ExtractHost(string? rawUrlOrHost)
    {
        if (string.IsNullOrWhiteSpace(rawUrlOrHost))
            return null;

        var trimmed = rawUrlOrHost.Trim();
        if (
            Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            && !string.IsNullOrWhiteSpace(uri.Host)
        )
            return uri.Host.TrimEnd('.').ToLowerInvariant();

        return trimmed.TrimEnd('.').ToLowerInvariant();
    }

    private static bool MatchesHostOrSubdomain(string candidate, string? reservedHost) =>
        !string.IsNullOrWhiteSpace(reservedHost)
        && (
            candidate.Equals(reservedHost, StringComparison.OrdinalIgnoreCase)
            || candidate.EndsWith($".{reservedHost}", StringComparison.OrdinalIgnoreCase)
        );
}
