using Core.Application.Abstractions;
using Core.Application.Messaging;

namespace Identity.Application.Commands.Admin;

public sealed record BulkUpdateAdminsStatusCommand(
    IEnumerable<Guid>? Ids,
    bool IsActive,
    string? Search = null,
    bool? CurrentStatus = null
) : ICommand<int>, IRequireFeature
{
    public string RequiredFeatureName => "Identity.BulkOperations.Enabled";
}
