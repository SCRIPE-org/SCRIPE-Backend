using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Admin;

public sealed record BulkUpdateAdminsStatusCommand(
    IEnumerable<Guid>? Ids,
    bool IsActive,
    string? Search = null,
    bool? CurrentStatus = null
) : IRequest<Result<int>>, IRequireFeature
{
    public string RequiredFeatureName => "Identity.BulkOperations.Enabled";
}
