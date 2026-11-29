using Core.Application.Common;
using Identity.Application.DTOs.OAuthApplication;

namespace Identity.Application.Queries.OAuthApplication;

/// <summary>
/// Get OAuth application by encrypted ID.
/// </summary>
public sealed record GetOAuthApplicationByIdQuery(string Id)
    : IQuery<Result<OAuthApplicationResponse>>;
