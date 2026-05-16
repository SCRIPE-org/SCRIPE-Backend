using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Admin;

public sealed record BulkDeleteAdminsCommand(
    string? TenantId = null,
    string? Search = null,
    bool? IsActive = null,
    IEnumerable<Guid>? Ids = null
) : IRequest<Result<int>>, IRequireFeature
{
    public string RequiredFeatureName => "Identity.BulkOperations.Enabled";
}
