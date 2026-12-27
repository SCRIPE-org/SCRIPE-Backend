using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Settings;

namespace CRM.Application.Queries.Settings;

/// <summary>
/// Searches active, tenant-scoped CRM assignees (operational users and teams) for assignment dialogs and follow-up pickers.
/// </summary>
public sealed record LookupCrmAssigneesQuery(string? Search = null, string? Kind = null)
    : IQuery<Result<IReadOnlyList<CrmAssigneeLookupItemDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
