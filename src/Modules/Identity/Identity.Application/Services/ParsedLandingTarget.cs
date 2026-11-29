namespace Identity.Application.Services;

/// <summary>
/// Parsed representation of a structured startup landing target token.
/// </summary>
/// <param name="Kind">Target token classification.</param>
/// <param name="Key">Workspace key or menu slug when <see cref="Kind"/> is Workspace or MenuItem; otherwise <c>null</c>.</param>
/// <param name="NormalizedToken">Canonical lowercase ASCII token string.</param>
public readonly record struct ParsedLandingTarget(
    LandingTargetKind Kind,
    string? Key,
    string NormalizedToken
);
