using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface IJobDefinitionRepository : IRepository<JobDefinition, Guid>
{
    Task<(IReadOnlyList<JobDefinition> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<JobDefinition> Items, int TotalCount)> GetPagedSortedAsync(
        int page,
        int pageSize,
        string? search,
        bool? isActive,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, isActive, ct);

    Task<JobDefinition?> GetByCodeAsync(
        string code,
        Guid? tenantId,
        CancellationToken ct = default
    );
}
