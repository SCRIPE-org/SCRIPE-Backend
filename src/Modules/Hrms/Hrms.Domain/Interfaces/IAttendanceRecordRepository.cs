using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface IAttendanceRecordRepository : IRepository<AttendanceRecord, Guid>
{
    Task<AttendanceRecord?> GetByStaffMemberAndDateAsync(
        Guid staffMemberId,
        DateOnly date,
        CancellationToken ct = default
    );
    Task<AttendanceRecord?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default);
    Task<List<AttendanceRecord>> GetByDateRangeAsync(
        DateOnly startDate,
        DateOnly endDate,
        Guid? branchId = null,
        Guid? staffMemberId = null,
        CancellationToken ct = default
    );
    Task<List<AttendanceRecord>> GetByStaffMemberAndDateRangeAsync(
        Guid staffMemberId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default
    );
}
