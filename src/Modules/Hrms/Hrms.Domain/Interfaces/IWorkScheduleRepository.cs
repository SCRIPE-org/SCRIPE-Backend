using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface IWorkScheduleRepository : IRepository<WorkSchedule, Guid>
{
    Task<(IReadOnlyList<WorkSchedule> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<WorkSchedule> Items, int TotalCount)> GetPagedSortedAsync(
        int page,
        int pageSize,
        string? search,
        bool? isActive,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, isActive, ct);

    Task<WorkSchedule?> GetByIdWithDaysAsync(Guid id, CancellationToken ct = default);

    Task<WorkSchedule?> GetByCodeAsync(string code, Guid? tenantId, CancellationToken ct = default);
}
