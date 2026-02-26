using Core.Application.Abstractions;
using Core.Application.Messaging;

namespace Identity.Application.Commands.Admin;

public sealed record BulkDeleteAdminsCommand(
    string? TenantId = null,
    string? Search = null,
    bool? IsActive = null,
    IEnumerable<Guid>? Ids = null
) : ICommand<int>, IRequireFeature
{
    public string RequiredFeatureName => "Identity.BulkOperations.Enabled";
}
