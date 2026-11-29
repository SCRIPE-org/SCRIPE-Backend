using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface IShiftTemplateRepository : IRepository<ShiftTemplate, Guid>
{
    Task<(IReadOnlyList<ShiftTemplate> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default);

    Task<ShiftTemplate?> GetByCodeAsync(string code, Guid? tenantId, CancellationToken ct = default);
}
