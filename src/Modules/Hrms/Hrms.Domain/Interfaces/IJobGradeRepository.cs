using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface IJobGradeRepository : IRepository<JobGrade, Guid>
{
    Task<(IReadOnlyList<JobGrade> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default);

    Task<JobGrade?> GetByCodeAsync(string code, Guid? tenantId, CancellationToken ct = default);
}
