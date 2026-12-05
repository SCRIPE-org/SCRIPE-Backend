using Academy.Domain.Enums;

namespace Academy.Application.DTOs;

public sealed record SeasonDto(
    Guid Id,
    string NameEn,
    string NameAr,
    DateOnly StartDate,
    DateOnly EndDate,
    string Status,
    string? RowVersion = null
);

public sealed record ProgramDto(
    Guid Id,
    Guid SportId,
    Guid? DisciplineId,
    string Code,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    int MinAge,
    int MaxAge,
    string Level,
    string GenderCriteria,
    string Status,
    int Version,
    int GroupsCount = 0
);

public sealed record ProgramOfferingDto(
    Guid Id,
    Guid ProgramId,
    Guid BranchId,
    Guid SeasonId,
    Guid? ExternalLocationId,
    string NameEn,
    string NameAr,
    DateOnly StartDate,
    DateOnly EndDate,
    int MaxCapacity,
    int MinCapacity,
    int EnrolledCount,
    Guid? CatalogPriceDefinitionId,
    string Status,
    string? RowVersion = null
);

public sealed record ExternalLocationDto(
    Guid Id,
    Guid? BranchId,
    string NameEn,
    string NameAr,
    string? Address,
    string? ContactName,
    string? ContactPhone,
    string? Notes,
    string AvailabilityDisclaimer,
    bool IsActive
);
