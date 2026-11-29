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
        CancellationToken ct = default);

    Task<WorkSchedule?> GetByIdWithDaysAsync(Guid id, CancellationToken ct = default);

    Task<WorkSchedule?> GetByCodeAsync(string code, Guid? tenantId, CancellationToken ct = default);
}
