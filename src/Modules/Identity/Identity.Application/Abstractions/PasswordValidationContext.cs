namespace Identity.Application.Abstractions;

/// <summary>
/// Optional contextual attributes used during password validation to reject passwords
/// containing personal or workspace identifiers (username, email local-part, name, tenant code/name).
/// </summary>
public sealed record PasswordValidationContext(
    Guid? TenantId = null,
    string? Email = null,
    string? Username = null,
    string? FirstName = null,
    string? LastName = null,
    string? TenantName = null,
    string? TenantCode = null
);
