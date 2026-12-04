using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface IPublicHolidayRepository : IRepository<PublicHoliday, Guid>
{
    Task<IReadOnlyList<PublicHoliday>> GetByYearAsync(
        int year,
        Guid? branchId = null,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<PublicHoliday>> GetByDateRangeAsync(
        DateOnly startDate,
        DateOnly endDate,
        Guid? branchId = null,
        CancellationToken ct = default
    );
    Task<bool> ExistsOnDateAsync(
        DateOnly date,
        Guid? branchId = null,
        Guid? excludeId = null,
        CancellationToken ct = default
    );
}
