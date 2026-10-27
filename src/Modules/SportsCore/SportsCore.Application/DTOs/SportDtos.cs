namespace SportsCore.Application.DTOs;

public sealed record SportDto(
    Guid Id,
    string Code,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    bool IsActive
);

public sealed record DisciplineDto(
    Guid Id,
    Guid SportId,
    string Code,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    bool IsActive
);
