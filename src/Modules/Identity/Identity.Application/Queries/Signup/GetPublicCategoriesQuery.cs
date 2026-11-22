using Core.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Queries.Signup;

/// <summary>
/// Query to list public vertical categories with caching.
/// </summary>
public sealed record GetPublicCategoriesQuery(
    string? Currency,
    string Lang,
    string? IpAddress,
    string? CfCountryHeader,
    string? XCountryCodeHeader,
    string? DebugCountryHeaderOrQuery,
    bool IsCloudflareOriginVerified
) : IQuery<IReadOnlyList<PublicCategoryDto>>;
