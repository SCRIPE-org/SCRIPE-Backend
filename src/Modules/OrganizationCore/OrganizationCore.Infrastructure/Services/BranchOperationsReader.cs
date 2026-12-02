using Core.Application.Abstractions;
using Core.Application.Common;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Infrastructure.Services;

public sealed class BranchOperationsReader(IBranchRepository branches) : IBranchOperationsReader
{
    public async Task<Result<BranchOperationsSummary>> GetActiveByIdAsync(
        Guid tenantId,
        Guid branchId,
        CancellationToken ct = default
    )
    {
        var branch = await branches.GetByIdAsync(branchId, ct);
        return branch is { IsActive: true, IsDeleted: false } && branch.TenantId == tenantId
            ? new BranchOperationsSummary(branch.Id, tenantId, branch.Name, branch.TimeZone)
            : Error.NotFound("The referenced active branch was not found.");
    }
}
