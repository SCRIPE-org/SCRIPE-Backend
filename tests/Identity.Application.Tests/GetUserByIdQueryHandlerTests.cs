using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.DTOs.User;
using Identity.Application.Queries.User;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Regression tests for the GetAdminByIdQueryHandler cross-tenant role/permission disclosure fix:
/// a caller restricted to a single tenant must never see a genuinely multi-tenant admin's
/// roles/permissions from OTHER tenants, even though the admin itself is legitimately visible
/// because it shares one tenant with the caller.
/// </summary>
public sealed class GetUserByIdQueryHandlerTests
{
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetUserByIdQueryHandler _handler;
    private readonly Guid _adminId = Guid.NewGuid();
    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();

    public GetUserByIdQueryHandlerTests()
    {
        _idEncryption.TryDecrypt("encrypted-admin-id").Returns(_adminId);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        _handler = new GetUserByIdQueryHandler(
            _adminRepository,
            _idEncryption,
            _dataScopeService,
            _mapper,
            _l
        );
    }

    private global::Identity.Domain.Entities.User BuildMultiTenantAdmin()
    {
        var permissionA = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "tenantA_resource",
            Action = "view",
        };
        var permissionB = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "tenantB_resource",
            Action = "view",
        };

        var roleA = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "Role A",
            NameAr = "Role A",
            Code = "ROLE_A",
            TenantId = _tenantA,
        };
        roleA.RolePermissions.Add(
            new RolePermission
            {
                RoleId = roleA.Id,
                Role = roleA,
                PermissionId = permissionA.Id,
                Permission = permissionA,
            }
        );

        var roleB = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "Role B",
            NameAr = "Role B",
            Code = "ROLE_B",
            TenantId = _tenantB,
        };
        roleB.RolePermissions.Add(
            new RolePermission
            {
                RoleId = roleB.Id,
                Role = roleB,
                PermissionId = permissionB.Id,
                Permission = permissionB,
            }
        );

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = _adminId,
            Username = "multi-tenant-admin",
            TenantId = null,
        };
        admin.UserRoles.Add(
            new UserRole
            {
                UserId = _adminId,
                RoleId = roleA.Id,
                Role = roleA,
                TenantId = _tenantA,
                IsActive = true,
            }
        );
        admin.UserRoles.Add(
            new UserRole
            {
                UserId = _adminId,
                RoleId = roleB.Id,
                Role = roleB,
                TenantId = _tenantB,
                IsActive = true,
            }
        );

        return admin;
    }

    /// <summary>
    /// Stand-in for what a naive IMapper.Map&lt;AdminResponse&gt; would produce straight from the
    /// full admin graph (both tenants' roles/permissions, unfiltered). The handler must never
    /// return this as-is for a tenant-restricted caller -- only its own post-mapping
    /// re-derivation (computed from real domain data, not the mapper) may narrow it.
    /// </summary>
    private static UserResponse StubUnfilteredResponse(
        global::Identity.Domain.Entities.User admin
    ) =>
        new(
            Id: "encrypted-admin-id",
            Username: admin.Username,
            FirstName: null,
            LastName: null,
            PhoneNumber: null,
            Email: null,
            ProfileImageUrl: null,
            IsActive: true,
            LastLoginAt: null,
            CreatedAt: admin.CreatedAt,
            ModifiedAt: null,
            Notes: null,
            Roles: [],
            Permissions: ["tenantA_resource.view", "tenantB_resource.view"],
            TenantId: null,
            TenantName: null,
            IsSuperAdmin: false,
            IsProtected: false,
            IsAccountActivated: true,
            MustChangePassword: false
        );

    [Fact]
    public async Task Handle_ShouldOnlyExposeRolesAndPermissions_FromTenantsTheCallerCanAccess()
    {
        var admin = BuildMultiTenantAdmin();
        _adminRepository.GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _dataScopeService
            .GetAccessibleTenantIdsAsync("users.view", Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _tenantA });
        _mapper.Map<UserResponse>(admin).Returns(StubUnfilteredResponse(admin));
        _mapper
            .Map<IReadOnlyList<UserRoleResponse>>(Arg.Any<IReadOnlyList<UserRole>>())
            .Returns(
                new List<UserRoleResponse>
                {
                    new(
                        "encrypted-role-a",
                        "Role A",
                        "Role A",
                        "ROLE_A",
                        "encrypted-tenant-a",
                        "Tenant A",
                        false,
                        null
                    ),
                }
            );

        var result = await _handler.Handle(
            new GetUserByIdQuery("encrypted-admin-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result
            .Value.Permissions.Should()
            .ContainSingle()
            .Which.Should()
            .Be("tenantA_resource.view");
        result.Value.Permissions.Should().NotContain("tenantB_resource.view");
        result.Value.Roles.Should().ContainSingle();

        _mapper
            .Received(1)
            .Map<IReadOnlyList<UserRoleResponse>>(
                Arg.Is<IReadOnlyList<UserRole>>(roles =>
                    roles.Count == 1 && roles[0].TenantId == _tenantA
                )
            );
    }

    [Fact]
    public async Task Handle_ShouldReturnUnfilteredResponse_ForGlobalSuperAdminCaller()
    {
        var admin = BuildMultiTenantAdmin();
        _adminRepository.GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>()).Returns(admin);
        // null accessibleTenantIds == global/super-admin caller: no restriction, no re-derivation.
        _dataScopeService
            .GetAccessibleTenantIdsAsync("users.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        var unfiltered = StubUnfilteredResponse(admin);
        _mapper.Map<UserResponse>(admin).Returns(unfiltered);

        var result = await _handler.Handle(
            new GetUserByIdQuery("encrypted-admin-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(unfiltered);
        _mapper
            .DidNotReceive()
            .Map<IReadOnlyList<UserRoleResponse>>(Arg.Any<IReadOnlyList<UserRole>>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenAdminOnlyHasRolesInInaccessibleTenants()
    {
        var admin = BuildMultiTenantAdmin();
        _adminRepository.GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>()).Returns(admin);
        // Caller can access neither Tenant A nor Tenant B -- admin must be entirely hidden.
        _dataScopeService
            .GetAccessibleTenantIdsAsync("users.view", Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { Guid.NewGuid() });

        var result = await _handler.Handle(
            new GetUserByIdQuery("encrypted-admin-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        _mapper.DidNotReceiveWithAnyArgs().Map<UserResponse>(default!);
    }
}
