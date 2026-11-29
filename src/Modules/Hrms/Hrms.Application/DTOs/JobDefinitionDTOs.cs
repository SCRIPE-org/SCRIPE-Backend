namespace Hrms.Application.DTOs;

public sealed record JobDefinitionResponse(
    string Id,
    string Code,
    string Title,
    string? Description,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

public sealed record JobDefinitionListResponse(
    string Id,
    string Code,
    string Title,
    string? Description,
    bool IsActive,
    DateTime CreatedAt
);

public sealed class CreateJobDefinitionRequest
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class UpdateJobDefinitionRequest
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
}
