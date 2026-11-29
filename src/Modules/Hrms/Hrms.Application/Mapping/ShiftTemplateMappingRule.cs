using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

public sealed class ShiftTemplateMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<ShiftTemplate, ShiftTemplateResponse>(),
        ObjectMappingPair.Create<ShiftTemplate, ShiftTemplateListResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public ShiftTemplateMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not ShiftTemplate entity)
        {
            return null;
        }

        var startFormatted = entity.StartTime.ToString(@"hh\:mm");
        var endFormatted = entity.EndTime.ToString(@"hh\:mm");
        var formattedTime = entity.IsOvernight
            ? $"{startFormatted} - {endFormatted} (+1)"
            : $"{startFormatted} - {endFormatted}";

        if (destinationType == typeof(ShiftTemplateListResponse))
        {
            return new ShiftTemplateListResponse(
                _ids.Encrypt(entity.Id),
                entity.Code,
                entity.Name,
                entity.Description,
                startFormatted,
                endFormatted,
                entity.IsOvernight,
                entity.BreakMinutes,
                entity.DurationHours,
                entity.GraceLateMinutes,
                entity.GraceEarlyDepartureMinutes,
                entity.IsActive,
                formattedTime,
                entity.CreatedAt
            );
        }

        if (destinationType == typeof(ShiftTemplateResponse))
        {
            return new ShiftTemplateResponse(
                _ids.Encrypt(entity.Id),
                entity.Code,
                entity.Name,
                entity.Description,
                startFormatted,
                endFormatted,
                entity.IsOvernight,
                entity.BreakMinutes,
                entity.DurationHours,
                entity.GraceLateMinutes,
                entity.GraceEarlyDepartureMinutes,
                entity.IsActive,
                formattedTime,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No ShiftTemplate mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'.");
    }
}
