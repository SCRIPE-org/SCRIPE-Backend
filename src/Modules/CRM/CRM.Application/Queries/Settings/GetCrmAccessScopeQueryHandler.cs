using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.DTOs;
using CRM.Domain.Enums;

namespace CRM.Application.Queries.Settings;

/// <summary>
/// Resolves the caller's Option D Bound Grant CRM record visibility ceiling and provenance label
/// for workspace UI badges and adaptive filter bars.
/// </summary>
public sealed class GetCrmAccessScopeQueryHandler
    : IRequestHandler<GetCrmAccessScopeQuery, Result<CrmAccessScopeSummaryDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;

    public GetCrmAccessScopeQueryHandler(
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy
    )
    {
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
    }

    public async Task<Result<CrmAccessScopeSummaryDto>> Handle(
        GetCrmAccessScopeQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var callerUserId = _currentUser.Id;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        }

        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized(
                "NotAuthenticated",
                "An authenticated user context is required."
            );
        }

        CrmGrantEntityType? targetEntityType = ParseEntityType(request.EntityType);
        var summary = await _visibilityPolicy.ResolveAccessScopeSummaryAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            targetEntityType,
            ct
        );

        return Result.Success(summary);
    }

    private static CrmGrantEntityType? ParseEntityType(string? entityType)
    {
        if (string.IsNullOrWhiteSpace(entityType))
            return null;

        return entityType.Trim().ToLowerInvariant() switch
        {
            "lead" or "leads" => CrmGrantEntityType.Lead,
            "opportunity" or "opportunities" or "deal" or "deals" => CrmGrantEntityType.Opportunity,
            "account" or "accounts" => CrmGrantEntityType.Account,
            "contact" or "contacts" => CrmGrantEntityType.Contact,
            "activity" or "activities" => CrmGrantEntityType.Activity,
            _ => null,
        };
    }
}
