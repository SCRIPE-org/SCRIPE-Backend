using System.Linq.Expressions;
using Core.Application.Abstractions;
using CRM.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Authorization;

/// <summary>
/// Strictly composes optional workspace view-narrowing filters (<c>scope</c>, <c>ownerUserId</c>,
/// <c>ownerTeamId</c>, <c>pipelineId</c>) via SQL-translatable <c>AND</c> intersection with the
/// server-authoritative Option D visibility ceiling. View filters can ONLY narrow — never widen.
/// </summary>
public static class CrmViewNarrowingComposer
{
    public static Expression<Func<TEntity, bool>> ApplyNarrowing<TEntity>(
        Expression<Func<TEntity, bool>> visibilityCeiling,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerTeamIds,
        CrmActiveGrants activeGrants,
        IIdEncryptionService idEncryption,
        string? scope = null,
        string? ownerUserId = null,
        string? ownerTeamId = null,
        string? pipelineId = null
    )
        where TEntity : class, ICrmScopedRecord
    {
        var result = visibilityCeiling;

        var normalizedScope = scope?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(normalizedScope) && normalizedScope != "all")
        {
            if (normalizedScope == "mine")
            {
                Expression<Func<TEntity, bool>> minePred = e => e.OwnerUserId == callerUserId;
                result = CrmDisplayNameResolutionHelper.CombineAnd(result, minePred);
            }
            else if (normalizedScope == "unassigned")
            {
                Expression<Func<TEntity, bool>> unassignedPred = e => !e.OwnerUserId.HasValue;
                result = CrmDisplayNameResolutionHelper.CombineAnd(result, unassignedPred);
            }
            else if (normalizedScope == "team")
            {
                var teamIds = new HashSet<Guid>(callerTeamIds);
                foreach (var grantedTeamId in activeGrants.GrantedTeamIds)
                {
                    teamIds.Add(grantedTeamId);
                }

                if (teamIds.Count == 0)
                {
                    Expression<Func<TEntity, bool>> emptyPred = _ => false;
                    return CrmDisplayNameResolutionHelper.CombineAnd(result, emptyPred);
                }

                var teamIdList = teamIds.ToList();
                Expression<Func<TEntity, bool>> teamPred = e =>
                    e.OwnerTeamId.HasValue && teamIdList.Contains(e.OwnerTeamId.Value);
                result = CrmDisplayNameResolutionHelper.CombineAnd(result, teamPred);
            }
        }

        if (!string.IsNullOrWhiteSpace(ownerUserId))
        {
            if (TryResolveWireGuid(ownerUserId, idEncryption, out var targetOwnerId))
            {
                Expression<Func<TEntity, bool>> ownerPred = e => e.OwnerUserId == targetOwnerId;
                result = CrmDisplayNameResolutionHelper.CombineAnd(result, ownerPred);
            }
            else
            {
                Expression<Func<TEntity, bool>> invalidOwnerPred = _ => false;
                return CrmDisplayNameResolutionHelper.CombineAnd(result, invalidOwnerPred);
            }
        }

        if (!string.IsNullOrWhiteSpace(ownerTeamId))
        {
            if (TryResolveWireGuid(ownerTeamId, idEncryption, out var targetTeamId))
            {
                Expression<Func<TEntity, bool>> teamFilterPred = e => e.OwnerTeamId == targetTeamId;
                result = CrmDisplayNameResolutionHelper.CombineAnd(result, teamFilterPred);
            }
            else
            {
                Expression<Func<TEntity, bool>> invalidTeamPred = _ => false;
                return CrmDisplayNameResolutionHelper.CombineAnd(result, invalidTeamPred);
            }
        }

        if (!string.IsNullOrWhiteSpace(pipelineId) && typeof(TEntity) == typeof(CrmOpportunity))
        {
            if (TryResolveWireGuid(pipelineId, idEncryption, out var targetPipelineId))
            {
                var param = Expression.Parameter(typeof(TEntity), "e");
                var prop = Expression.Property(param, nameof(CrmOpportunity.PipelineId));
                var eq = Expression.Equal(
                    prop,
                    Expression.Constant(targetPipelineId, prop.Type)
                );
                var pipelinePred = Expression.Lambda<Func<TEntity, bool>>(eq, param);
                result = CrmDisplayNameResolutionHelper.CombineAnd(result, pipelinePred);
            }
            else
            {
                Expression<Func<TEntity, bool>> invalidPipelinePred = _ => false;
                return CrmDisplayNameResolutionHelper.CombineAnd(result, invalidPipelinePred);
            }
        }

        return result;
    }

    public static bool TryResolveWireGuid(
        string raw,
        IIdEncryptionService idEncryption,
        out Guid resolved
    )
    {
        var trimmed = raw.Trim();
        var decrypted = idEncryption.TryDecrypt(trimmed);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            resolved = decrypted.Value;
            return true;
        }

        if (Guid.TryParse(trimmed, out var parsed) && parsed != Guid.Empty)
        {
            resolved = parsed;
            return true;
        }

        resolved = Guid.Empty;
        return false;
    }
}
