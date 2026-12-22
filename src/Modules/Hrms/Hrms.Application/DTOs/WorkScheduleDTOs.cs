namespace Hrms.Application.DTOs;

public sealed record WorkScheduleDayDto(
    int DayOfWeek,
    bool IsWorkingDay,
    string? StartTime,
    string? EndTime,
    int BreakMinutes,
    decimal ExpectedHours
);

public sealed record WorkScheduleResponse(
    string Id,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    decimal WeeklyHours,
    int GraceLateMinutes,
    int GraceEarlyDepartureMinutes,
    List<WorkScheduleDayDto> Days,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

public sealed record WorkScheduleListResponse(
    string Id,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    decimal WeeklyHours,
    int WorkingDaysCount,
    DateTime CreatedAt,
    int GraceLateMinutes = 0,
    int GraceEarlyDepartureMinutes = 0,
    IReadOnlyList<WorkScheduleDayDto>? Days = null
);

public sealed class CreateWorkScheduleRequest
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int GraceLateMinutes { get; set; } = 15;
    public int GraceEarlyDepartureMinutes { get; set; } = 15;
    public List<WorkScheduleDayDto> Days { get; set; } = new();
}

public sealed class UpdateWorkScheduleRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public int GraceLateMinutes { get; set; } = 15;
    public int GraceEarlyDepartureMinutes { get; set; } = 15;
    public List<WorkScheduleDayDto> Days { get; set; } = new();
}
