using AstraFlow.Mediator;
using Core.Application.Settings;
using Identity.Application.Common;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Application.Queries.Signup;

/// <summary>
/// Handler for CheckSubdomainAvailabilityQuery.
/// Validates subdomain format, checks against reserved words and existing tenants.
/// </summary>
public sealed class CheckSubdomainAvailabilityQueryHandler
    : IRequestHandler<CheckSubdomainAvailabilityQuery, SubdomainCheckResult>
{
    private readonly ITenantDomainRepository _tenantDomainRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CheckSubdomainAvailabilityQueryHandler> _logger;
    private readonly string _platformDomain;

    /// <summary>
    /// Initializes a new instance of <see cref="CheckSubdomainAvailabilityQueryHandler"/>.
    /// </summary>
    /// <param name="tenantDomainRepository">Repository for querying verified tenant domain mappings.</param>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="configuration">Application configuration provider.</param>
    /// <param name="logger">Logger for diagnostic and operational telemetry.</param>
    /// <param name="tenancySettings">Configured multi-tenancy platform settings.</param>
    public CheckSubdomainAvailabilityQueryHandler(
        ITenantDomainRepository tenantDomainRepository,
        ITenantRepository tenantRepository,
        IConfiguration configuration,
        ILogger<CheckSubdomainAvailabilityQueryHandler> logger,
        IOptions<TenancySettings> tenancySettings
    )
    {
        _tenantDomainRepository = tenantDomainRepository;
        _tenantRepository = tenantRepository;
        _configuration = configuration;
        _logger = logger;
        _platformDomain = tenancySettings.Value.PlatformDomain;
    }

    /// <summary>
    /// Handles <see cref="CheckSubdomainAvailabilityQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="SubdomainCheckResult"/> indicating availability or rejection reason.</returns>
    public async Task<SubdomainCheckResult> Handle(
        CheckSubdomainAvailabilityQuery request,
        CancellationToken ct
    )
    {
        var subdomain = ReservedSubdomainPolicy.Normalize(request.Subdomain);

        // 1. Validate format: 3-30 chars, [a-z0-9] + hyphens, no leading/trailing/consecutive hyphens
        if (!ReservedSubdomainPolicy.IsValidFormat(subdomain))
        {
            return new SubdomainCheckResult(
                Available: false,
                Suggestion: null,
                Reason: "invalid_format"
            );
        }

        // 2. Check reserved words (union of built-in list and Signup:ReservedSubdomains config)
        var reservedSubdomains = ReservedSubdomainPolicy.GetReservedSet(_configuration);
        if (reservedSubdomains.Contains(subdomain))
        {
            var suggestion = await FindAvailableSuggestionAsync(subdomain, reservedSubdomains, ct);
            return new SubdomainCheckResult(
                Available: false,
                Suggestion: suggestion,
                Reason: "reserved"
            );
        }

        // 3. Check existing tenant domains
        var domainExists = await _tenantDomainRepository.DomainExistsAsync(
            $"{subdomain}.{_platformDomain}",
            ct: ct
        );

        if (domainExists)
        {
            var suggestion = await FindAvailableSuggestionAsync(subdomain, reservedSubdomains, ct);
            return new SubdomainCheckResult(
                Available: false,
                Suggestion: suggestion,
                Reason: "taken"
            );
        }

        // 4. Check existing tenant codes
        var tenantExists = await _tenantRepository.CodeExistsAsync(subdomain, ct: ct);
        if (tenantExists)
        {
            var suggestion = await FindAvailableSuggestionAsync(subdomain, reservedSubdomains, ct);
            return new SubdomainCheckResult(
                Available: false,
                Suggestion: suggestion,
                Reason: "taken"
            );
        }

        return new SubdomainCheckResult(Available: true, Suggestion: null, Reason: null);
    }

    /// <summary>
    /// Find an available alternative subdomain by appending suffixes.
    /// Tries: {name}-1, {name}-2, {name}-3, {name}-team, {name}-app, {name}-hq
    /// </summary>
    private async Task<string?> FindAvailableSuggestionAsync(
        string subdomain,
        IReadOnlySet<string> reservedSubdomains,
        CancellationToken ct
    )
    {
        var suffixes = new[] { "-1", "-2", "-3", "-team", "-app", "-hq" };

        foreach (var suffix in suffixes)
        {
            var candidate = subdomain + suffix;
            if (candidate.Length > 30)
                continue;

            if (reservedSubdomains.Contains(candidate))
                continue;

            var domainExists = await _tenantDomainRepository.DomainExistsAsync(
                $"{candidate}.{_platformDomain}",
                ct: ct
            );
            var tenantExists = await _tenantRepository.CodeExistsAsync(candidate, ct: ct);

            if (!domainExists && !tenantExists)
            {
                return candidate;
            }
        }

        return null; // No suggestion found
    }
}
