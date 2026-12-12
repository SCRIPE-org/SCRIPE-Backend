namespace Compliance.Application.Queries.DataInventory;

/// <summary>
/// Returns the tenant's data inventory items (GDPR Art. 30 RoPA).
/// Platform-global items (TenantId = null) are also returned for reference.
/// Pass TenantId = null only for SuperAdmin cross-tenant views.
/// </summary>
public sealed record GetDataInventoryQuery(Guid? TenantId, int Page, int PageSize, string? Search)
    : IQuery<Result<object>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Compliance.Enabled";
}
