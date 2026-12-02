namespace Identity.Application.DTOs.Tenant;

/// <summary>Request to reset draft branding to a known baseline.</summary>
public record ResetBrandingRequest
{
    /// <summary>Published, GlobalDefault, or FactoryDefault</summary>
    public string Type { get; init; } = "Published";
}
