using Core.Application.Common;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Keeps tests for unrelated create/update rules focused on those rules while the real scope
/// policy has its own complete actor/context/compatibility matrix coverage.
/// </summary>
internal static class CustomFieldScopePolicyTestDouble
{
    public static ICustomFieldScopePolicy AllowManagement()
    {
        var policy = Substitute.For<ICustomFieldScopePolicy>();
        policy
            .ResolveCreateScope(Arg.Any<CustomFieldScope?>(), Arg.Any<bool?>())
            .Returns(
                new CustomFieldScopeDecision(
                    CustomFieldScope.Tenant,
                    Guid.NewGuid(),
                    false,
                    true,
                    false
                )
            );
        policy
            .ResolveExistingScope(Arg.Any<Entity>())
            .Returns(call =>
            {
                var field = call.Arg<Entity>();
                var scope = CustomFieldScopeContract.FromSource(
                    field.TenantId,
                    field.IsGloballyAvailable
                );
                return new CustomFieldScopeDecision(
                    scope,
                    field.TenantId,
                    CustomFieldScopeContract.IsGloballyAvailable(scope),
                    CanManage: true,
                    IsInherited: false
                );
            });
        policy
            .ValidateUpdateScope(Arg.Any<Entity>(), Arg.Any<CustomFieldScope?>(), Arg.Any<bool?>())
            .Returns(Result.Success());
        return policy;
    }
}
