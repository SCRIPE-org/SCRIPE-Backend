namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Input DTO for a single group restriction.
/// </summary>
public sealed record GroupRestrictionInput(
    string PermissionCode,
    IReadOnlyList<string> RestrictedFields
);
