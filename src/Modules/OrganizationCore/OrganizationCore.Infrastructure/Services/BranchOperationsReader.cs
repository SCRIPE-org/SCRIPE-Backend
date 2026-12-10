using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Infrastructure.Persistence;

namespace OrganizationCore.Infrastructure.Services;

/// <summary>
/// Cross-module read adapter exposing active <see cref="OrganizationCore.Domain.Entities.Branch"/>
/// records via <see cref="IBranchOperationsReader"/>.
/// </summary>
public sealed class BranchOperationsReader(
    IBranchRepository branches,
    OrganizationCoreDbContext? dbContext = null,
    IRlsElevationScope? rlsElevation = null
) : IBranchOperationsReader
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

    public async Task<IReadOnlyList<BranchOperationsSummary>> GetActiveByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty)
        {
            return Array.Empty<BranchOperationsSummary>();
        }

        if (dbContext is not null)
        {
            using var rlsScope = rlsElevation?.Begin(
                RlsElevationReason.IdentityResolution,
                "BranchOperationsReader.GetActiveByTenant"
            )
                ?? RlsElevationScope.BeginAmbient(
                    RlsElevationReason.IdentityResolution,
                    "BranchOperationsReader.GetActiveByTenant"
                );

            return await dbContext
                .Branches.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(b => b.TenantId == tenantId && b.IsActive && !b.IsDeleted)
                .OrderBy(b => b.Name)
                .Select(b => new BranchOperationsSummary(b.Id, tenantId, b.Name, b.TimeZone))
                .ToListAsync(ct);
        }

        var found = await branches.FindAsync(
            b => b.TenantId == tenantId && b.IsActive && !b.IsDeleted,
            ct
        );
        return found
            .OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase)
            .Select(b => new BranchOperationsSummary(b.Id, tenantId, b.Name, b.TimeZone))
            .ToArray();
    }
}
