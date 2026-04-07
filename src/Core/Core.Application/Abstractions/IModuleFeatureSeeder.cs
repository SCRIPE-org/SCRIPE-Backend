namespace Core.Application.Abstractions;

/// <summary>
/// Interface for modules to register their enforceable features.
/// Modules implement this in their DependencyInjection.cs to declare
/// features that can be included in tenant user plans.
///
/// Usage:
/// <code>
/// public class ErpFeatureSeeder : IModuleFeatureSeeder
/// {
///     public IEnumerable&lt;ModuleFeatureDefinitionDto&gt; GetFeatures() => new[]
///     {
///         new ModuleFeatureDefinitionDto
///         {
///             Key = "erp.max_invoices_per_month",
///             Module = "ERP",
///             DisplayNameEn = "Max Invoices Per Month",
///             DisplayNameAr = "الحد الأقصى للفواتير شهرياً",
///             Type = "Numeric",
///             DefaultValue = "50",
///             IsEnforceable = true,
///             Unit = "invoices",
///         }
///     };
/// }
/// </code>
/// </summary>
public interface IModuleFeatureSeeder
{
    /// <summary>
    /// Returns all features this module provides for user plan building.
    /// Called at application startup to populate the ModuleFeatureDefinition table.
    /// </summary>
    IEnumerable<ModuleFeatureDefinitionDto> GetFeatures();
}

/// <summary>
/// DTO for registering a module feature at startup.
/// </summary>
public record ModuleFeatureDefinitionDto
{
    /// <summary>Unique feature key (e.g., "erp.max_invoices_per_month")</summary>
    public required string Key { get; init; }

    /// <summary>Module name (e.g., "ERP", "HR", "Chat")</summary>
    public required string Module { get; init; }

    /// <summary>English display name</summary>
    public required string DisplayNameEn { get; init; }

    /// <summary>Arabic display name</summary>
    public required string DisplayNameAr { get; init; }

    /// <summary>English description (optional)</summary>
    public string? DescriptionEn { get; init; }

    /// <summary>Arabic description (optional)</summary>
    public string? DescriptionAr { get; init; }

    /// <summary>Value type: "Boolean", "Numeric", "String"</summary>
    public required string Type { get; init; }

    /// <summary>Default value when not explicitly set in a plan</summary>
    public required string DefaultValue { get; init; }

    /// <summary>If true, MediatR pipeline enforces this feature at runtime</summary>
    public bool IsEnforceable { get; init; }

    /// <summary>Unit of measurement (e.g., "invoices", "GB", "users")</summary>
    public string? Unit { get; init; }

    /// <summary>Display sort order</summary>
    public int SortOrder { get; init; }
}
