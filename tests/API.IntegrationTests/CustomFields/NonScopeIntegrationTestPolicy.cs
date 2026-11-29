using Core.Application.Abstractions;
using Core.Application.Common;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;

namespace API.IntegrationTests.CustomFields;

using Entity = global::CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Keeps older persistence/value-type integration fixtures focused on their original concern after
/// scope policy became a required handler dependency. The real HTTP contract tests resolve the
/// production policy from the host; this test-only policy merely preserves each fixture's existing
/// tenant stamp and never participates in scope assertions.
/// </summary>
internal sealed class NonScopeIntegrationTestPolicy(ICurrentUser currentUser)
    : ICustomFieldScopePolicy
{
    public Result<CustomFieldScopeDecision> ResolveCreateScope(
        CustomFieldScope? requestedScope,
        bool? legacyIsGlobal
    )
    {
        if (requestedScope is not null)
        {
            return Result.Success(
                requestedScope.Value switch
                {
                    CustomFieldScope.Tenant => new CustomFieldScopeDecision(
                        CustomFieldScope.Tenant,
                        currentUser.TenantId,
                        false,
                        true,
                        false
                    ),
                    CustomFieldScope.PlatformOnly => new CustomFieldScopeDecision(
                        CustomFieldScope.PlatformOnly,
                        null,
                        false,
                        true,
                        false
                    ),
                    CustomFieldScope.Global => new CustomFieldScopeDecision(
                        CustomFieldScope.Global,
                        null,
                        true,
                        true,
                        false
                    ),
                    _ => throw new ArgumentOutOfRangeException(nameof(requestedScope)),
                }
            );
        }

        var scope =
            currentUser.TenantId.HasValue ? CustomFieldScope.Tenant
            : legacyIsGlobal == true ? CustomFieldScope.Global
            : CustomFieldScope.PlatformOnly;

        return Result.Success(
            new CustomFieldScopeDecision(
                scope,
                currentUser.TenantId,
                scope == CustomFieldScope.Global,
                true,
                false
            )
        );
    }

    public CustomFieldScopeDecision ResolveExistingScope(Entity field)
    {
        var scope = CustomFieldScopeContract.FromSource(field.TenantId, field.IsGloballyAvailable);
        return new(scope, field.TenantId, scope == CustomFieldScope.Global, true, false);
    }

    public Result ValidateUpdateScope(
        Entity field,
        CustomFieldScope? requestedScope,
        bool? legacyIsGlobal
    ) => Result.Success();
}
