namespace Hrms.Application.DTOs;

public sealed record ShiftTemplateResponse(
    string Id,
    string Code,
    string Name,
    string? Description,
    string StartTime,
    string EndTime,
    bool IsOvernight,
    int BreakMinutes,
    decimal DurationHours,
    int GraceLateMinutes,
    int GraceEarlyDepartureMinutes,
    bool IsActive,
    string FormattedTime,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

public sealed record ShiftTemplateListResponse(
    string Id,
    string Code,
    string Name,
    string? Description,
    string StartTime,
    string EndTime,
    bool IsOvernight,
    int BreakMinutes,
    decimal DurationHours,
    int GraceLateMinutes,
    int GraceEarlyDepartureMinutes,
    bool IsActive,
    string FormattedTime,
    DateTime CreatedAt
);

public sealed class CreateShiftTemplateRequest
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public int BreakMinutes { get; set; }
    public int GraceLateMinutes { get; set; } = 15;
    public int GraceEarlyDepartureMinutes { get; set; } = 15;
}

public sealed class UpdateShiftTemplateRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public int BreakMinutes { get; set; }
    public int GraceLateMinutes { get; set; } = 15;
    public int GraceEarlyDepartureMinutes { get; set; } = 15;
    public bool IsActive { get; set; } = true;
}
