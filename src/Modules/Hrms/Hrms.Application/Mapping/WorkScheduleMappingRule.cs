using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

public sealed class WorkScheduleMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<WorkSchedule, WorkScheduleResponse>(),
        ObjectMappingPair.Create<WorkSchedule, WorkScheduleListResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public WorkScheduleMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not WorkSchedule entity)
        {
            return null;
        }

        if (destinationType == typeof(WorkScheduleListResponse))
        {
            var workingDaysCount = entity.Days?.Count(d => d.IsWorkingDay) ?? 0;
            return new WorkScheduleListResponse(
                _ids.Encrypt(entity.Id),
                entity.Code,
                entity.Name,
                entity.Description,
                entity.IsActive,
                entity.WeeklyHours,
                workingDaysCount,
                entity.CreatedAt
            );
        }

        if (destinationType == typeof(WorkScheduleResponse))
        {
            var days = entity.Days != null
                ? entity.Days
                    .OrderBy(d => (int)d.DayOfWeek)
                    .Select(d => new WorkScheduleDayDto(
                        (int)d.DayOfWeek,
                        d.IsWorkingDay,
                        d.StartTime?.ToString(@"hh\:mm"),
                        d.EndTime?.ToString(@"hh\:mm"),
                        d.BreakMinutes,
                        d.ExpectedHours
                    ))
                    .ToList()
                : new List<WorkScheduleDayDto>();

            return new WorkScheduleResponse(
                _ids.Encrypt(entity.Id),
                entity.Code,
                entity.Name,
                entity.Description,
                entity.IsActive,
                entity.WeeklyHours,
                entity.GraceLateMinutes,
                entity.GraceEarlyDepartureMinutes,
                days,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No WorkSchedule mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'.");
    }
}
