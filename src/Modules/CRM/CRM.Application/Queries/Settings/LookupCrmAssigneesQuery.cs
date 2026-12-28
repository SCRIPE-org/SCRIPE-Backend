using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Settings;

namespace CRM.Application.Queries.Settings;

/// <summary>
/// Searches active operational users, customer accounts and teams for CRM assignments within the tenant.
/// </summary>
public sealed record LookupCrmAssigneesQuery(string? Search = null, string? Kind = null)
    : IQuery<Result<IReadOnlyList<CrmAssigneeLookupItemDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
