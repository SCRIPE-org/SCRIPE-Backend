using Core.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Queries.Signup;

/// <summary>
/// Query to list public editions filtered by category and currency.
/// </summary>
public sealed record GetPublicEditionsQuery(
    string? CategoryId,
    string? Currency,
    string Lang,
    string? IpAddress,
    string? CfCountryHeader,
    string? XCountryCodeHeader,
    string? DebugCountryHeaderOrQuery,
    bool IsCloudflareOriginVerified
) : IQuery<IReadOnlyList<PublicEditionDto>>;
