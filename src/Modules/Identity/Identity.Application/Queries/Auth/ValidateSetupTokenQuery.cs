using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Validate an account setup token (public endpoint, no auth required).
/// Returns basic info so the frontend can display the setup form.
/// </summary>
public sealed record ValidateSetupTokenQuery(string Token)
    : IQuery<Result<SetupTokenInfo>>,
        IPreAuthRlsRequest;
