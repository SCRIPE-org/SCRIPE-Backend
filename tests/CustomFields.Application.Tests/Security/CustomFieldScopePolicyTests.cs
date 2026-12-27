using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.Policies;

namespace CustomFields.Application.Tests.Security;

using Entity = CustomFields.Domain.Entities.CustomField;

public sealed class CustomFieldScopePolicyTests
{
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ICustomFieldScopePolicy _policy;

    public CustomFieldScopePolicyTests()
    {
        _policy = new CustomFieldScopePolicy(_currentUser, _localizer);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public void ResolveCreateScope_ShouldDeriveTenantScope_ForSafeLegacyTenantInput(bool? isGlobal)
    {
        var tenantId = ArrangeTenantActor();

        var result = _policy.ResolveCreateScope(null, isGlobal);

        result.IsSuccess.Should().BeTrue();
        result
            .Value.Should()
            .Be(
                new CustomFieldScopeDecision(CustomFieldScope.Tenant, tenantId, false, true, false)
            );
    }

    [Fact]
    public void ResolveCreateScope_ShouldAcceptExplicitTenantScope_InTenantContext()
    {
        var tenantId = ArrangeTenantActor();

        var result = _policy.ResolveCreateScope(CustomFieldScope.Tenant, null);

        result.IsSuccess.Should().BeTrue();
        result.Value.Scope.Should().Be(CustomFieldScope.Tenant);
        result.Value.TenantId.Should().Be(tenantId);
        result.Value.IsGloballyAvailable.Should().BeFalse();
    }

    [Theory]
    [InlineData(CustomFieldScope.PlatformOnly)]
    [InlineData(CustomFieldScope.Global)]
    public void ResolveCreateScope_ShouldUseSameForbiddenFamily_WhenTenantRequestsPlatformOwnedScope(
        CustomFieldScope requestedScope
    )
    {
        ArrangeTenantActor();

        var result = _policy.ResolveCreateScope(requestedScope, null);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(CustomFieldScopeErrorCodes.Forbidden);
        result.Error.Type.Should().Be(Core.Application.Common.ErrorType.Forbidden);
    }

    [Fact]
    public void ResolveCreateScope_ShouldRejectPlatformScope_WhenSuperUserIsDrilledIntoTenant()
    {
        var tenantId = Guid.NewGuid();
        ArrangePlatformSuperUser(tenantId, tenantId);

        var result = _policy.ResolveCreateScope(CustomFieldScope.Global, true);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(CustomFieldScopeErrorCodes.Forbidden);
    }

    [Theory]
    [InlineData(CustomFieldScope.PlatformOnly, false)]
    [InlineData(CustomFieldScope.Global, true)]
    public void ResolveCreateScope_ShouldAcceptExplicitPlatformOwnedScope_OnlyForTrustedPlatformSuperUser(
        CustomFieldScope requestedScope,
        bool isGlobal
    )
    {
        ArrangePlatformSuperUser();

        var result = _policy.ResolveCreateScope(requestedScope, isGlobal);

        result.IsSuccess.Should().BeTrue();
        result.Value.Scope.Should().Be(requestedScope);
        result.Value.TenantId.Should().BeNull();
        result.Value.IsGloballyAvailable.Should().Be(isGlobal);
        result.Value.IsInherited.Should().BeFalse();
        result.Value.CanManage.Should().BeTrue();
    }

    [Fact]
    public void ResolveCreateScope_ShouldRejectPlatformAuthority_WhenEffectiveTenantIsNotNull()
    {
        ArrangePlatformSuperUser();
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());

        var result = _policy.ResolveCreateScope(CustomFieldScope.PlatformOnly, false);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(CustomFieldScopeErrorCodes.Forbidden);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public void ResolveCreateScope_ShouldRequireScope_InTrustedPlatformContext_WhenLegacyDoesNotRequestGlobal(
        bool? isGlobal
    )
    {
        ArrangePlatformSuperUser();

        var result = _policy.ResolveCreateScope(null, isGlobal);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(CustomFieldScopeErrorCodes.Required);
    }

    [Fact]
    public void ResolveCreateScope_ShouldMapLegacyTrueToGlobal_OnlyInTrustedPlatformContext()
    {
        ArrangePlatformSuperUser();

        var result = _policy.ResolveCreateScope(null, true);

        result.IsSuccess.Should().BeTrue();
        result.Value.Scope.Should().Be(CustomFieldScope.Global);
        result.Value.TenantId.Should().BeNull();
        result.Value.IsGloballyAvailable.Should().BeTrue();
    }

    [Theory]
    [InlineData(CustomFieldScope.PlatformOnly, null)]
    [InlineData(CustomFieldScope.Global, null)]
    [InlineData(null, true)]
    public void ResolveCreateScope_ShouldUseSameForbiddenFamily_ForUntrustedNoTenantCaller(
        CustomFieldScope? scope,
        bool? isGlobal
    )
    {
        ArrangeAuthenticatedActorWithoutTenant(isSuperUser: false);

        var result = _policy.ResolveCreateScope(scope, isGlobal);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(CustomFieldScopeErrorCodes.Forbidden);
    }

    [Fact]
    public void ResolveCreateScope_ShouldNotTrustSpoofedTenantId_FromUnauthenticatedCaller()
    {
        _currentUser.IsAuthenticated.Returns(false);
        _currentUser.Id.Returns((Guid?)null);
        _currentUser.TenantId.Returns(Guid.NewGuid());

        var result = _policy.ResolveCreateScope(CustomFieldScope.Tenant, false);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(CustomFieldScopeErrorCodes.Forbidden);
    }

    [Theory]
    [InlineData(CustomFieldScope.Tenant, true)]
    [InlineData(CustomFieldScope.PlatformOnly, true)]
    [InlineData(CustomFieldScope.Global, false)]
    public void ResolveCreateScope_ShouldRejectConflictingNewAndLegacyInputs(
        CustomFieldScope scope,
        bool isGlobal
    )
    {
        ArrangePlatformSuperUser();

        var result = _policy.ResolveCreateScope(scope, isGlobal);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(CustomFieldScopeErrorCodes.Conflict);
    }

    [Theory]
    [InlineData(CustomFieldScope.Tenant, false)]
    [InlineData(CustomFieldScope.PlatformOnly, false)]
    [InlineData(CustomFieldScope.Global, true)]
    public void ResolveExistingScope_ShouldDeriveScopeFromTheSourceColumns(
        CustomFieldScope expectedScope,
        bool isGloballyAvailable
    )
    {
        ArrangePlatformSuperUser();
        var entity = new Entity
        {
            TenantId = expectedScope == CustomFieldScope.Tenant ? Guid.NewGuid() : null,
            IsGloballyAvailable = isGloballyAvailable,
        };

        var decision = _policy.ResolveExistingScope(entity);

        decision.Scope.Should().Be(expectedScope);
        (decision.TenantId == entity.TenantId).Should().BeTrue();
        decision.IsGloballyAvailable.Should().Be(isGloballyAvailable);
    }

    [Fact]
    public void ResolveExistingScope_ShouldNormalizeIllegalLegacyTenantGlobalState_ToTenantAndSuppressGlobalFlag()
    {
        var tenantId = ArrangeTenantActor();
        var entity = new Entity { TenantId = tenantId, IsGloballyAvailable = true };

        var decision = _policy.ResolveExistingScope(entity);

        decision.Scope.Should().Be(CustomFieldScope.Tenant);
        decision.IsGloballyAvailable.Should().BeFalse();
        decision.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public void ResolveExistingScope_ShouldMarkGlobalAsInheritedAndReadOnly_InTenantContext()
    {
        ArrangeTenantActor();
        var entity = new Entity { TenantId = null, IsGloballyAvailable = true };

        var decision = _policy.ResolveExistingScope(entity);

        decision.Scope.Should().Be(CustomFieldScope.Global);
        decision.IsInherited.Should().BeTrue();
        decision.CanManage.Should().BeFalse();
    }

    [Fact]
    public void ResolveExistingScope_ShouldAllowDrilledSuperUserToManageOnlyTheTenantDefinition()
    {
        var tenantId = Guid.NewGuid();
        ArrangePlatformSuperUser(tenantId, tenantId);

        var tenantDecision = _policy.ResolveExistingScope(
            new Entity { TenantId = tenantId, IsGloballyAvailable = false }
        );
        var globalDecision = _policy.ResolveExistingScope(
            new Entity { TenantId = null, IsGloballyAvailable = true }
        );

        tenantDecision.CanManage.Should().BeTrue();
        globalDecision.CanManage.Should().BeFalse();
        globalDecision.IsInherited.Should().BeTrue();
    }

    [Theory]
    [InlineData(CustomFieldScope.Tenant, false)]
    [InlineData(CustomFieldScope.PlatformOnly, false)]
    [InlineData(CustomFieldScope.Global, true)]
    public void ValidateUpdateScope_ShouldAllowACompatibilityEcho_WithoutMutatingScope(
        CustomFieldScope scope,
        bool isGlobal
    )
    {
        var entity = ArrangeExistingScope(scope);

        var result = _policy.ValidateUpdateScope(entity, scope, isGlobal);

        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(CustomFieldScope.Tenant, CustomFieldScope.Global)]
    [InlineData(CustomFieldScope.PlatformOnly, CustomFieldScope.Global)]
    [InlineData(CustomFieldScope.Global, CustomFieldScope.PlatformOnly)]
    public void ValidateUpdateScope_ShouldRejectEveryAttemptedScopeChange(
        CustomFieldScope existingScope,
        CustomFieldScope requestedScope
    )
    {
        var entity = ArrangeExistingScope(existingScope);

        var result = _policy.ValidateUpdateScope(entity, requestedScope, null);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(CustomFieldScopeErrorCodes.Immutable);
    }

    private Guid ArrangeTenantActor()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.ClaimTenantId.Returns(tenantId);
        _currentUser.IsOperationalUser.Returns(true);
        _currentUser.HasPermission("custom-fields.update").Returns(true);
        return tenantId;
    }

    private void ArrangePlatformSuperUser(Guid? tenantId = null, Guid? contextTenantId = null)
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.IsOperationalUser.Returns(true);
        _currentUser.IsSuperUser.Returns(true);
        _currentUser.ClaimTenantId.Returns((Guid?)null);
        _currentUser.ContextTenantId.Returns(contextTenantId);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.HasPermission("custom-fields.update").Returns(true);
    }

    private void ArrangeAuthenticatedActorWithoutTenant(bool isSuperUser)
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.IsOperationalUser.Returns(true);
        _currentUser.IsSuperUser.Returns(isSuperUser);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.ClaimTenantId.Returns((Guid?)null);
        _currentUser.ContextTenantId.Returns((Guid?)null);
    }

    private Entity ArrangeExistingScope(CustomFieldScope scope)
    {
        if (scope == CustomFieldScope.Tenant)
        {
            var tenantId = ArrangeTenantActor();
            return new Entity { TenantId = tenantId, IsGloballyAvailable = false };
        }

        ArrangePlatformSuperUser();
        return new Entity
        {
            TenantId = null,
            IsGloballyAvailable = scope == CustomFieldScope.Global,
        };
    }
}
