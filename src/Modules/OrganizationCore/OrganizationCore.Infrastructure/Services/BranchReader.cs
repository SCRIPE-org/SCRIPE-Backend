using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Infrastructure.Services;

/// <summary>
/// Default <see cref="IBranchReader"/> implementation delegating to <see cref="IBranchRepository"/>.
/// </summary>
public sealed class BranchReader : IBranchReader
{
    private readonly IBranchRepository _repository;

    public BranchReader(IBranchRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<BranchSummary>> GetByIdAsync(
        Guid tenantId,
        Guid branchId,
        CancellationToken ct = default
    )
    {
        var branch = await _repository.GetByIdAsync(branchId, ct);

        if (branch is null || branch.IsDeleted || branch.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, "The referenced branch was not found.");
        }

        return new BranchSummary(
            branch.Id,
            tenantId,
            branch.Name,
            null,
            branch.IsActive,
            branch.TimeZone
        );
    }

    public async Task<IReadOnlyDictionary<Guid, BranchSummary>> GetByIdsAsync(
        Guid tenantId,
        IEnumerable<Guid> branchIds,
        CancellationToken ct = default
    )
    {
        var map = new Dictionary<Guid, BranchSummary>();
        if (branchIds is null || tenantId == Guid.Empty)
        {
            return map;
        }

        var branches = await _repository.GetByIdsAsync(tenantId, branchIds, ct);
        if (branches is null)
        {
            return map;
        }

        foreach (var branch in branches)
        {
            if (branch.IsDeleted || branch.TenantId != tenantId)
            {
                continue;
            }

            map[branch.Id] = new BranchSummary(
                branch.Id,
                tenantId,
                branch.Name,
                null,
                branch.IsActive,
                branch.TimeZone
            );
        }

        return map;
    }
}
