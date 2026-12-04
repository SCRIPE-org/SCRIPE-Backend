using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface IAttendanceRecordCorrectionRepository
    : IRepository<AttendanceRecordCorrection, Guid>
{
    Task<List<AttendanceRecordCorrection>> GetByAttendanceRecordIdAsync(
        Guid attendanceRecordId,
        CancellationToken ct = default
    );
}
