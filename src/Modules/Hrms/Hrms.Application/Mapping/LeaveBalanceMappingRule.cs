using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

public sealed class LeaveBalanceMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<LeaveBalance, LeaveBalanceResponse>(),
        ObjectMappingPair.Create<LeaveBalanceMovement, LeaveBalanceMovementResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public LeaveBalanceMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is LeaveBalance balance && destinationType == typeof(LeaveBalanceResponse))
        {
            return new LeaveBalanceResponse(
                _ids.Encrypt(balance.Id),
                _ids.Encrypt(balance.StaffMemberId),
                string.Empty, // Populated by handler or enricher
                string.Empty,
                balance.LeaveYear,
                balance.EntitledDays,
                balance.OpeningBalanceDays,
                balance.CarriedOverDays,
                balance.AdjustedDays,
                balance.UsedDays,
                balance.RemainingDays,
                balance.PriorServiceYears,
                balance.HasVerifiedDisability,
                balance.IsHazardousLocation,
                balance.CompanyPolicyDaysOverride,
                balance.EntitlementRuleApplied,
                balance.RequiresReview,
                balance.ReviewReason,
                balance.Notes,
                balance.ModifiedAt ?? balance.CreatedAt
            );
        }

        if (source is LeaveBalanceMovement movement && destinationType == typeof(LeaveBalanceMovementResponse))
        {
            return new LeaveBalanceMovementResponse(
                _ids.Encrypt(movement.Id),
                _ids.Encrypt(movement.LeaveBalanceId),
                _ids.Encrypt(movement.StaffMemberId),
                movement.MovementType,
                movement.AmountDays,
                movement.BalanceAfter,
                movement.Reason,
                movement.ReferenceId.HasValue ? _ids.Encrypt(movement.ReferenceId.Value) : null,
                movement.IdempotencyKey,
                movement.CreatedAt
            );
        }

        return null;
    }
}
