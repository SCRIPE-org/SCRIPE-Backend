using Core.Domain.Entities;

namespace Communication.Application.DTOs.Templates;

public sealed record MessageTemplateResponse(
    Guid Id,
    string Key,
    MessageChannel Channel,
    string? Subject,
    string Body,
    string Language,
    bool IsActive,
    string? Description,
    string? Category,
    int Version
);

public sealed record MessageTemplateListResponse(
    Guid Id,
    string Key,
    MessageChannel Channel,
    string? Subject,
    bool IsActive,
    string? Category,
    int Version,
    DateTime? LastModifiedAt
);
