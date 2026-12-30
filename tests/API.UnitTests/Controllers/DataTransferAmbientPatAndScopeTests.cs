using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// ORG-NART-12 regression tests verifying <see cref="DataTransferActorSnapshot"/> preserves
/// <see cref="ICurrentUser.IsPersonalAccessToken"/> inside <see cref="DataExchangeAmbientContext"/>
/// and <see cref="DataScopeService"/> fails closed to <see cref="DataScope.Own"/> for unrecognized
/// scope strings.
/// </summary>
public sealed class DataTransferAmbientPatAndScopeTests
{
    [Fact]
    public void DataExchangeAmbientContext_Capture_ShouldPreserveIsPersonalAccessToken()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var ambientSource = Substitute.For<ICurrentUser>();
        ambientSource.Id.Returns(userId);
        ambientSource.IsAuthenticated.Returns(true);
        ambientSource.Username.Returns("pat.worker");
        ambientSource.IsOperationalUser.Returns(true);
        ambientSource.IsSuperUser.Returns(false);
        ambientSource.IsSystemProtectedUser.Returns(false);
        ambientSource.IsPersonalAccessToken.Returns(true);
        ambientSource.ClaimTenantId.Returns(tenantId);
        ambientSource.ContextTenantId.Returns(tenantId);
        ambientSource.TenantId.Returns(tenantId);
        ambientSource.Roles.Returns(["DATA_EXPORT"]);
        ambientSource.Permissions.Returns(new HashSet<string>(["academy-athletes.view"]));
        ambientSource.PermissionScopes.Returns(new Dictionary<string, string>());
        ambientSource.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        var snapshot = DataExchangeAmbientContext.Capture(ambientSource);
        snapshot.Should().NotBeNull();
        snapshot!.IsPersonalAccessToken.Should().BeTrue();

        var httpAccessor = Substitute.For<IHttpContextAccessor>();
        httpAccessor.HttpContext.Returns((HttpContext?)null);
        var currentUser = new CurrentUserService(
            httpAccessor,
            Substitute.For<ILogger<CurrentUserService>>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IUserPermissionCache>(),
            Substitute.For<ITenantHierarchyService>()
        );

        currentUser.IsPersonalAccessToken.Should().BeFalse();

        using (DataExchangeAmbientContext.Begin(snapshot))
        {
            currentUser.IsPersonalAccessToken.Should().BeTrue();
        }

        currentUser.IsPersonalAccessToken.Should().BeFalse();
    }

    [Theory]
    [InlineData("unknown_scope")]
    [InlineData("tenant_override_typo")]
    [InlineData("")]
    public async Task DataScopeService_UnrecognizedPermissionScope_ShouldFailClosedToOwn(
        string rawScope
    )
    {
        var tenantId = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(Guid.NewGuid());
        user.IsAuthenticated.Returns(true);
        user.ClaimTenantId.Returns(tenantId);
        user.TenantId.Returns(tenantId);
        user.IsSuperUser.Returns(false);
        user.IsSystemProtectedUser.Returns(false);
        user.HasPermission("academy-athletes.view").Returns(true);
        user.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["academy-athletes.view"] = rawScope,
            }
        );

        var scopeService = new DataScopeService(user);

        var effectiveScope = await scopeService.GetEffectiveScopeAsync(
            "academy-athletes.view",
            CancellationToken.None
        );
        effectiveScope.Should().Be(DataScope.Own);
    }
}
