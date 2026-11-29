using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Application.Mapping;

public sealed class LeaveRequestMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<LeaveRequest, LeaveRequestResponse>(),
        ObjectMappingPair.Create<LeaveRequest, LeaveRequestListResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public LeaveRequestMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not LeaveRequest entity)
        {
            return null;
        }

        if (destinationType == typeof(LeaveRequestListResponse))
        {
            return new LeaveRequestListResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.StaffMemberId),
                string.Empty, // Enriched by handler
                string.Empty,
                null,
                null,
                _ids.Encrypt(entity.LeaveTypeId),
                string.Empty,
                string.Empty,
                string.Empty,
                LeaveCategory.Annual,
                true,
                entity.StartDate,
                entity.EndDate,
                entity.TotalDays,
                entity.Status,
                !string.IsNullOrWhiteSpace(entity.AttachmentMediaId) || !string.IsNullOrWhiteSpace(entity.AttachmentFileName),
                entity.CreatedAt
            );
        }

        if (destinationType == typeof(LeaveRequestResponse))
        {
            return new LeaveRequestResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.StaffMemberId),
                string.Empty, // Enriched by handler
                string.Empty,
                null,
                null,
                _ids.Encrypt(entity.LeaveTypeId),
                string.Empty,
                string.Empty,
                string.Empty,
                LeaveCategory.Annual,
                true,
                entity.StartDate,
                entity.EndDate,
                entity.TotalDays,
                entity.Status,
                entity.Reason,
                entity.AttachmentMediaId,
                entity.AttachmentFileName,
                entity.DecisionByUserId,
                entity.DecisionAt,
                entity.DecisionReason,
                entity.CancellationReason,
                entity.CancelledAt,
                entity.CancelledByUserId,
                entity.CreatedAt
            );
        }

        return null;
    }
}
