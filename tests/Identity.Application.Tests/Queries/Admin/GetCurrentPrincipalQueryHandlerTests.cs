using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Admin;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using NSubstitute;

namespace Identity.Application.Tests.Queries.Admin;

/// <summary>
/// Unit tests verifying tenant-context parity and cross-tenant boundaries for
/// <see cref="GetCurrentPrincipalQueryHandler"/> across home, drill-down, and membership modes.
/// </summary>
public sealed class GetCurrentPrincipalQueryHandlerTests : IDisposable
{
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly IAdminSecurityService _adminSecurityService =
        Substitute.For<IAdminSecurityService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly GetCurrentPrincipalQueryHandler _handler;

    public GetCurrentPrincipalQueryHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _handler = new GetCurrentPrincipalQueryHandler(
            _adminRepository,
            _currentUser,
            _mapper,
            _localizer,
            _cache,
            _adminSecurityService,
            _permissionCache
        );
    }

    public void Dispose() => _cache.Dispose();

    [Fact]
    public async Task Handle_TenantAdminDrillingDownIntoChildTenant_SucceedsUsingHomeClaimTenantId()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var childTenantId = Guid.NewGuid();

        _currentUser.Id.Returns(adminId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns(childTenantId);
        _currentUser.TenantId.Returns(childTenantId);
        _currentUser.IsMembershipContext.Returns(false);

        var admin = CreateActiveAdmin(adminId, homeTenantId, isSuperAdmin: true);
        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _adminSecurityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    ["SUPER_ADMIN"],
                    ["admins.view", "tenants.drill_down"],
                    homeTenantId,
                    $"/{homeTenantId}/",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        _mapper
            .Map<AdminResponse>(admin)
            .Returns(CreateMappedResponse(adminId, homeTenantId, isSuperAdmin: true));

        var result = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsSuperAdmin.Should().BeTrue();
        result.Value.Permissions.Should().Equal(["admins.view", "tenants.drill_down"]);
    }

    [Fact]
    public async Task Handle_CrossTenantForgedClaimTenantId_ReturnsUnauthorized()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();

        _currentUser.Id.Returns(adminId);
        _currentUser.ClaimTenantId.Returns(foreignTenantId);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.TenantId.Returns(foreignTenantId);

        var admin = CreateActiveAdmin(adminId, homeTenantId, isSuperAdmin: false);
        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var result = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
    }

    [Fact]
    public async Task Handle_TenantClaimTargetingPlatformAdmin_ReturnsUnauthorized()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        _currentUser.Id.Returns(adminId);
        _currentUser.ClaimTenantId.Returns(tenantId);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.TenantId.Returns(tenantId);

        var platformAdmin = CreateActiveAdmin(adminId, tenantId: null, isSuperAdmin: true);
        _adminRepository
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(platformAdmin);

        var result = await _handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
    }

    [Fact]
    public async Task Handle_StandingMembershipContext_IsolatesCacheAndScopesPermissionsAndSuperAdmin()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var partnerTenantId = Guid.NewGuid();

        _currentUser.Id.Returns(adminId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.ContextTenantId.Returns(partnerTenantId);
        _currentUser.TenantId.Returns(partnerTenantId);
        _currentUser.IsMembershipContext.Returns(true);
        _currentUser.Permissions.Returns(["crm.leads.view"]);
        _currentUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());

        var admin = CreateActiveAdmin(adminId, homeTenantId, isSuperAdmin: true);
        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _adminSecurityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    ["SUPER_ADMIN"],
                    ["admins.view", "roles.manage"],
                    homeTenantId,
                    null,
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        _mapper
            .Map<AdminResponse>(admin)
            .Returns(CreateMappedResponse(adminId, homeTenantId, isSuperAdmin: true));

        var membershipResult = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );

        membershipResult.IsSuccess.Should().BeTrue();
        membershipResult.Value.IsSuperAdmin.Should().BeFalse();
        membershipResult.Value.Permissions.Should().Equal(["crm.leads.view"]);

        // Switching to drill-down on the same target tenant ID must not hit the membership cache entry.
        _currentUser.IsMembershipContext.Returns(false);
        var drillDownResult = await _handler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );

        drillDownResult.IsSuccess.Should().BeTrue();
        drillDownResult.Value.IsSuperAdmin.Should().BeTrue();
        drillDownResult.Value.Permissions.Should().Equal(["admins.view", "roles.manage"]);
    }

    private static Identity.Domain.Entities.Admin CreateActiveAdmin(
        Guid adminId,
        Guid? tenantId,
        bool isSuperAdmin
    ) =>
        new()
        {
            Id = adminId,
            Username = "principal-test",
            Email = "principal@test.local",
            TenantId = tenantId,
            IsSuperAdmin = isSuperAdmin,
            IsActive = true,
            IsAccountActivated = true,
            Tenant = tenantId.HasValue
                ? new Identity.Domain.Entities.Tenant
                {
                    Id = tenantId.Value,
                    Code = "HOME",
                    Name = "Home Club",
                    IsActive = true,
                }
                : null,
        };

    private static AdminResponse CreateMappedResponse(
        Guid adminId,
        Guid? tenantId,
        bool isSuperAdmin
    ) =>
        new(
            Id: adminId.ToString("N"),
            Username: "principal-test",
            FirstName: "Test",
            LastName: "Principal",
            PhoneNumber: null,
            Email: "principal@test.local",
            ProfileImageUrl: null,
            IsActive: true,
            LastLoginAt: null,
            CreatedAt: DateTime.UtcNow,
            ModifiedAt: null,
            Notes: null,
            Roles: [],
            Permissions: [],
            TenantId: tenantId?.ToString("N"),
            TenantName: tenantId.HasValue ? "Home Club" : null,
            IsSuperAdmin: isSuperAdmin,
            IsProtected: false,
            IsAccountActivated: true,
            MustChangePassword: false
        );
}
