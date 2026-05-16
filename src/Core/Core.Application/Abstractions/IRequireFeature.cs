namespace Core.Application.Abstractions;

/// <summary>
/// Marker interface for AstraFlow commands/queries that require a specific feature to be enabled.
/// When applied, the FeatureCheckBehavior pipeline verifies the feature is enabled for the
/// current tenant's Edition before executing the handler.
///
/// Usage:
/// <code>
/// public record CreateInvoiceCommand : IRequest<Result>&lt;Guid&gt;, IRequireFeature
/// {
///     public string RequiredFeatureName => "ERP.Enabled";
/// }
/// </code>
/// </summary>
public interface IRequireFeature
{
    /// <summary>
    /// The feature name that must be enabled for the current tenant.
    /// E.g. "Chat.Enabled", "HR.Enabled", "ERP.Enabled"
    /// </summary>
    string RequiredFeatureName { get; }
}
