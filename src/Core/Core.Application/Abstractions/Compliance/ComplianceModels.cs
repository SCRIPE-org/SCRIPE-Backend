namespace Core.Application.Abstractions.Compliance;

/// <summary>
/// Identifies whether a data subject is an admin-level user or a tenant end-user.
/// </summary>
public enum SubjectType
{
    Admin = 0,
    User = 1,
}

/// <summary>
/// A named section of exported user data contributed by a single module.
/// </summary>
public record UserDataExportSection(
    string ModuleName,
    Dictionary<string, object?> Data
);

/// <summary>
/// Result of an anonymization operation performed by a single module.
/// </summary>
public record AnonymizationResult(
    string ModuleName,
    int FieldsAnonymized,
    bool Success,
    string? Error = null
);

/// <summary>
/// Result of a data-processing restriction operation.
/// </summary>
public record RestrictionResult(
    string ModuleName,
    bool Success,
    string? Error = null
);
