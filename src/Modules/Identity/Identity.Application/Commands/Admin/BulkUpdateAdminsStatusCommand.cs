using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Command payload record used to execute state changes for bulk update admins status command.
/// Contains fields such as IsActive, Search, CurrentStatus, RequiredFeatureName.
/// </summary>
public sealed record BulkUpdateAdminsStatusCommand(
    IEnumerable<Guid>? Ids,
    bool IsActive,
    string? Search = null,
    bool? CurrentStatus = null
) : ICommand<int>, IRequireFeature
{
    public string RequiredFeatureName => "Identity.BulkOperations.Enabled";
}
