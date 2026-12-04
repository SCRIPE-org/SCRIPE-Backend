using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class AttendanceRecordCorrectionRepository
    : Repository<AttendanceRecordCorrection, Guid>,
        IAttendanceRecordCorrectionRepository
{
    public AttendanceRecordCorrectionRepository(HrmsDbContext context)
        : base(context) { }

    public Task<List<AttendanceRecordCorrection>> GetByAttendanceRecordIdAsync(
        Guid attendanceRecordId,
        CancellationToken ct = default
    )
    {
        return AsNoTracking()
            .Where(new NotDeletedSpec<AttendanceRecordCorrection>())
            .Where(c => c.AttendanceRecordId == attendanceRecordId)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync(ct);
    }
}
