using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Hrms.Application.Commands;

/// <summary>
/// Create a new staffCompetency
/// </summary>
public sealed record CreateStaffCompetencyCommand(
string StaffMemberId,
string CompetencyName,
string Level
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffCompetencies:"];
}

/// <summary>
/// Update an existing staffCompetency
/// </summary>
public sealed record UpdateStaffCompetencyCommand(
    string Id,
    string StaffMemberId,
    string CompetencyName,
    string Level
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffCompetencies:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "staffcompetencies" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from the controller name.
    /// </summary>
    public string RestrictableResource => "staffcompetencies";
}

/// <summary>
/// Delete a staffCompetency (soft delete)
/// </summary>
public sealed record DeleteStaffCompetencyCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffCompetencies:"];
}
