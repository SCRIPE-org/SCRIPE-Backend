using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Hrms.Application.Commands;

/// <summary>
/// Create a new staffAvailability
/// </summary>
public sealed record CreateStaffAvailabilityCommand(
string StaffMemberId,
int DayOfWeek,
string StartTime,
string EndTime,
bool IsAvailable
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffAvailabilities:"];
}

/// <summary>
/// Update an existing staffAvailability
/// </summary>
public sealed record UpdateStaffAvailabilityCommand(
    string Id,
    string StaffMemberId,
    int DayOfWeek,
    string StartTime,
    string EndTime,
    bool IsAvailable
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffAvailabilities:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "staffavailabilities" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from the controller name. No live
    /// PII/financial restriction candidate on this command today; the marker is wired for
    /// mechanism coverage per
    /// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>.
    /// </summary>
    public string RestrictableResource => "staffavailabilities";
}

/// <summary>
/// Delete a staffAvailability (soft delete)
/// </summary>
public sealed record DeleteStaffAvailabilityCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffAvailabilities:"];
}
