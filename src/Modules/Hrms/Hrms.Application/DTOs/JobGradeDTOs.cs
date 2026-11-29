namespace Hrms.Application.DTOs;

public sealed record JobGradeResponse(
    string Id,
    string Code,
    string Label,
    string? Description,
    int SortOrder,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

public sealed record JobGradeListResponse(
    string Id,
    string Code,
    string Label,
    string? Description,
    int SortOrder,
    bool IsActive,
    DateTime CreatedAt
);

public sealed class CreateJobGradeRequest
{
    public string Code { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class UpdateJobGradeRequest
{
    public string Code { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
}
