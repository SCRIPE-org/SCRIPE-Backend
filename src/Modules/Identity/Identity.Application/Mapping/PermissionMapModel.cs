using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Flat Permission detail projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class PermissionMapModel
{
    /// <summary>Gets or sets the encrypted permission identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the resource name.</summary>
    public string Resource { get; set; } = string.Empty;

    /// <summary>Gets or sets the action name.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>Gets or sets the composite permission code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the default grant scope.</summary>
    public string DefaultScope { get; set; } = string.Empty;

    /// <summary>Gets or sets the English permission description.</summary>
    public string? DescriptionEn { get; set; }

    /// <summary>Gets or sets the Arabic permission description.</summary>
    public string? DescriptionAr { get; set; }

    /// <summary>Gets or sets the English display name.</summary>
    public string? NameEn { get; set; }

    /// <summary>Gets or sets the Arabic display name.</summary>
    public string? NameAr { get; set; }

    /// <summary>Gets or sets the permission category.</summary>
    public string? Category { get; set; }

    /// <summary>Gets or sets the UI sort display order.</summary>
    public int DisplayOrder { get; set; }

    /// <summary>Gets or sets whether this permission is restricted to platform-host operations.</summary>
    public bool PlatformOnly { get; set; }
}
