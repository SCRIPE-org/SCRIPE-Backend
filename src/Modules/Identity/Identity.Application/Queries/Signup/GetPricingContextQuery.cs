using Core.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Queries.Signup;

/// <summary>
/// Get pricing context including client's country, recommended currency, and exchange rates.
/// </summary>
public sealed record GetPricingContextQuery(
    string? IpAddress,
    string? CfCountryHeader,
    string? XCountryCodeHeader,
    string? DebugCountryHeaderOrQuery,
    bool IsCloudflareOriginVerified
) : IQuery<PricingContextResponse>;
