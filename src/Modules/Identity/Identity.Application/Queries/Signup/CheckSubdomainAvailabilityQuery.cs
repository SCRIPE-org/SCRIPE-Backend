using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Queries.Signup;

/// <summary>
/// Check if a subdomain is available for registration.
/// Validates format, checks reserved words, and checks existing tenants.
/// </summary>
public sealed record CheckSubdomainAvailabilityQuery(string Subdomain)
    : IQuery<SubdomainCheckResult>,
        IPreAuthRlsRequest;
