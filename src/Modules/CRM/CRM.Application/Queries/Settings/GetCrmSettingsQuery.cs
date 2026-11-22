using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Settings;

namespace CRM.Application.Queries.Settings;

/// <summary>
/// Query to retrieve the current tenant's CRM settings, the caller's user preference overrides, and live exchange rates.
/// </summary>
public sealed record GetCrmSettingsQuery : IQuery<Result<CrmSettingsResponseDto>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "CRM.Enabled";
}
