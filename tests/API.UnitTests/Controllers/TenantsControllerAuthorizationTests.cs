using API.Controllers;
using AstraFlow.Mediator;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Tenant;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Controllers;

public sealed class TenantsControllerAuthorizationTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILogger<TenantsController> _logger = Substitute.For<
        ILogger<TenantsController>
    >();

    private readonly Guid _myTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly Guid _otherTenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private const string MyEncryptedTenantId = "enc_my_tenant";
    private const string OtherEncryptedTenantId = "enc_other_tenant";

    public TenantsControllerAuthorizationTests()
    {
        _idEncryption.TryDecrypt(MyEncryptedTenantId).Returns(_myTenantId);
        _idEncryption.TryDecrypt(OtherEncryptedTenantId).Returns(_otherTenantId);

        _currentUser.TenantId.Returns(_myTenantId);

        var sampleResponse = new TenantResponse(
            Id: MyEncryptedTenantId,
            Name: "My Tenant",
            Code: "MY_TENANT",
            ParentTenantId: null,
            ParentTenantName: null,
            HierarchyLevel: 1,
            Description: null,
            Address: null,
            IsActive: true,
            IsSuspended: false,
            SuspensionType: null,
            SuspensionReason: null,
            CreatedAt: DateTime.UtcNow,
            ChildCount: 0,
            AdminCount: 1,
            EditionName: "Free",
            EditionEndDate: null
        );

        _mediator
            .Send(Arg.Any<GetTenantByIdQuery>())
            .Returns(Result<TenantResponse>.Success(sampleResponse));

        _mediator
            .Send(Arg.Any<GetTenantStatsQuery>())
            .Returns(Result<TenantStatsResponse>.Success(new TenantStatsResponse()));
    }

    [Fact]
    public async Task GetTenant_WhenOwnTenantAndHasViewSelfPermission_AllowsAccess()
    {
        // Arrange
        _currentUser.HasPermission("tenants.view_self").Returns(true);
        _currentUser.HasPermission("tenants.view_details").Returns(false);

        var controller = new TenantsController(_mediator, _idEncryption, _currentUser, _logger);

        // Act
        var result = await controller.GetTenant(MyEncryptedTenantId);

        // Assert
        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task GetTenant_WhenOtherTenantAndHasOnlyViewSelfPermission_ReturnsForbid()
    {
        // Arrange
        _currentUser.HasPermission("tenants.view_self").Returns(true);
        _currentUser.HasPermission("tenants.view_details").Returns(false);

        var controller = new TenantsController(_mediator, _idEncryption, _currentUser, _logger);

        // Act
        var result = await controller.GetTenant(OtherEncryptedTenantId);

        // Assert
        result.Should().BeOfType<ForbidResult>();
    }

    [Fact]
    public async Task GetTenant_WhenOwnTenantAndLacksBothPermissions_ReturnsForbid()
    {
        // Arrange
        _currentUser.HasPermission("tenants.view_self").Returns(false);
        _currentUser.HasPermission("tenants.view_details").Returns(false);

        var controller = new TenantsController(_mediator, _idEncryption, _currentUser, _logger);

        // Act
        var result = await controller.GetTenant(MyEncryptedTenantId);

        // Assert
        result.Should().BeOfType<ForbidResult>();
    }

    [Fact]
    public async Task GetTenant_WhenOtherTenantAndHasViewDetailsAndCanAccessTenant_AllowsAccess()
    {
        // Arrange
        _currentUser.HasPermission("tenants.view_details").Returns(true);
        _currentUser.CanAccessTenant(_otherTenantId).Returns(true);

        var controller = new TenantsController(_mediator, _idEncryption, _currentUser, _logger);

        // Act
        var result = await controller.GetTenant(OtherEncryptedTenantId);

        // Assert
        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task GetTenantStats_WhenOwnTenantAndHasOnlyViewSelfPermission_ReturnsForbid()
    {
        // Arrange
        _currentUser.HasPermission("tenants.view_self").Returns(true);
        _currentUser.HasPermission("tenants.view_details").Returns(false);
        _currentUser.HasPermission("dashboard.view").Returns(false);

        var controller = new TenantsController(_mediator, _idEncryption, _currentUser, _logger);

        // Act
        var result = await controller.GetTenantStats(MyEncryptedTenantId);

        // Assert
        result.Should().BeOfType<ForbidResult>();
    }

    [Fact]
    public async Task GetTenantStats_WhenOtherTenantAndHasOnlyViewSelfPermission_ReturnsForbid()
    {
        // Arrange
        _currentUser.HasPermission("tenants.view_self").Returns(true);
        _currentUser.HasPermission("tenants.view_details").Returns(false);

        var controller = new TenantsController(_mediator, _idEncryption, _currentUser, _logger);

        // Act
        var result = await controller.GetTenantStats(OtherEncryptedTenantId);

        // Assert
        result.Should().BeOfType<ForbidResult>();
    }

    [Fact]
    public async Task GetTenantStats_WhenOwnTenantAndHasDashboardView_AllowsAccess()
    {
        // Arrange
        _currentUser.HasPermission("dashboard.view").Returns(true);
        _currentUser.HasPermission("tenants.view_self").Returns(false);
        _currentUser.HasPermission("tenants.view_details").Returns(false);

        var controller = new TenantsController(_mediator, _idEncryption, _currentUser, _logger);

        // Act
        var result = await controller.GetTenantStats(MyEncryptedTenantId);

        // Assert
        result.Should().BeOfType<OkObjectResult>();
    }
}
