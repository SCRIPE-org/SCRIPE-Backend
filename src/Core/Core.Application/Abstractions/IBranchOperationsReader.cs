using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>Canonical operational branch facts from OrganizationCore.</summary>
public sealed record BranchOperationsSummary(
    Guid BranchId,
    Guid TenantId,
    string BranchName,
    string? TimeZoneId
);

public interface IBranchOperationsReader
{
    /// <summary>Resolves an active branch. Missing, inactive and foreign branches return the same result.</summary>
    Task<Result<BranchOperationsSummary>> GetActiveByIdAsync(
        Guid tenantId,
        Guid branchId,
        CancellationToken ct = default
    );
}
