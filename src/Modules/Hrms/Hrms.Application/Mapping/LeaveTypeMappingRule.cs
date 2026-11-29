using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

public sealed class LeaveTypeMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<LeaveType, LeaveTypeResponse>(),
        ObjectMappingPair.Create<LeaveType, LeaveTypeListResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public LeaveTypeMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not LeaveType entity)
        {
            return null;
        }

        if (destinationType == typeof(LeaveTypeListResponse))
        {
            return new LeaveTypeListResponse(
                _ids.Encrypt(entity.Id),
                entity.NameEn,
                entity.NameAr,
                entity.Code,
                entity.Category,
                entity.DeductsFromAnnualBalance,
                entity.RequiresAttachment,
                entity.IsPaid,
                entity.IsActive
            );
        }

        if (destinationType == typeof(LeaveTypeResponse))
        {
            return new LeaveTypeResponse(
                _ids.Encrypt(entity.Id),
                entity.NameEn,
                entity.NameAr,
                entity.Code,
                entity.Category,
                entity.DeductsFromAnnualBalance,
                entity.MaxConsecutiveDays,
                entity.MaxDaysPerYear,
                entity.RequiresAttachment,
                entity.IsPaid,
                entity.IsActive,
                entity.Description,
                entity.CreatedAt
            );
        }

        return null;
    }
}
