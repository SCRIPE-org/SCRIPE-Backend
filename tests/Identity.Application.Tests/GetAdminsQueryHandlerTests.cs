using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Identity.Application.DTOs.User;
using Identity.Application.Queries.User;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class GetAdminsQueryHandlerTests
{
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly GetUsersQueryHandler _handler;

    public GetAdminsQueryHandlerTests()
    {
        _handler = new GetUsersQueryHandler(_adminRepository, _dataScopeService, _mapper);
    }

    [Fact]
    public async Task Handle_ProtectedAdmin_CannotBeModified()
    {
        // Arrange
        var protectedAdmin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "superadmin",
            IsProtected = true,
            IsSuperAdmin = true,
            TenantId = null,
        };
        var entities = new List<global::Identity.Domain.Entities.User> { protectedAdmin };

        _dataScopeService
            .GetAccessibleTenantIdsAsync("admins.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        _adminRepository
            .GetPagedAsync(1, 20, null, null, null, false, Arg.Any<CancellationToken>())
            .Returns((entities, 1));

        var dtos = new List<UserListResponse>
        {
            CreateDto(
                protectedAdmin.Id,
                protectedAdmin.Username,
                isSuperAdmin: true,
                isProtected: true,
                canModify: true
            ),
        };
        _mapper.Map<List<UserListResponse>>(entities).Returns(dtos);

        // Act
        var result = await _handler.Handle(
            new GetUsersQuery(1, 20, null, null),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Items[0].CanModify.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_SystemSuperAdmin_WhenLastInScope_CannotBeModified()
    {
        // Arrange
        var superAdmin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "superadmin",
            IsProtected = false,
            IsSuperAdmin = true,
            TenantId = null,
        };
        var entities = new List<global::Identity.Domain.Entities.User> { superAdmin };

        _dataScopeService
            .GetAccessibleTenantIdsAsync("admins.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        _adminRepository
            .GetPagedAsync(1, 20, null, null, null, false, Arg.Any<CancellationToken>())
            .Returns((entities, 1));

        _adminRepository.CountSystemAdminsAsync(Arg.Any<CancellationToken>()).Returns(1);

        var dtos = new List<UserListResponse>
        {
            CreateDto(
                superAdmin.Id,
                superAdmin.Username,
                isSuperAdmin: true,
                isProtected: false,
                canModify: true
            ),
        };
        _mapper.Map<List<UserListResponse>>(entities).Returns(dtos);

        // Act
        var result = await _handler.Handle(
            new GetUsersQuery(1, 20, null, null),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Items[0].CanModify.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_SystemOperatorOrAuditor_EvenWhenSystemAdminCountIsOne_CanBeModified()
    {
        // Arrange
        var opsAdmin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "opsadmin",
            IsProtected = false,
            IsSuperAdmin = false,
            TenantId = null,
        };
        var entities = new List<global::Identity.Domain.Entities.User> { opsAdmin };

        _dataScopeService
            .GetAccessibleTenantIdsAsync("admins.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        _adminRepository
            .GetPagedAsync(1, 20, null, null, null, false, Arg.Any<CancellationToken>())
            .Returns((entities, 1));

        _adminRepository.CountSystemAdminsAsync(Arg.Any<CancellationToken>()).Returns(1);

        var dtos = new List<UserListResponse>
        {
            CreateDto(
                opsAdmin.Id,
                opsAdmin.Username,
                isSuperAdmin: false,
                isProtected: false,
                canModify: true
            ),
        };
        _mapper.Map<List<UserListResponse>>(entities).Returns(dtos);

        // Act
        var result = await _handler.Handle(
            new GetUsersQuery(1, 20, null, null),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Items[0].CanModify.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_TenantAdmin_WhenMultipleAdminsInTenant_CanBeModified()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var assistantAdmin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "assistant.admin",
            IsProtected = false,
            IsSuperAdmin = false,
            TenantId = tenantId,
        };
        var entities = new List<global::Identity.Domain.Entities.User> { assistantAdmin };

        _dataScopeService
            .GetAccessibleTenantIdsAsync("admins.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        _adminRepository
            .GetPagedAsync(1, 20, null, null, null, false, Arg.Any<CancellationToken>())
            .Returns((entities, 1));

        _adminRepository.CountByTenantIdAsync(tenantId, Arg.Any<CancellationToken>()).Returns(3);

        var dtos = new List<UserListResponse>
        {
            CreateDto(
                assistantAdmin.Id,
                assistantAdmin.Username,
                isSuperAdmin: false,
                isProtected: false,
                canModify: true,
                tenantId: tenantId.ToString()
            ),
        };
        _mapper.Map<List<UserListResponse>>(entities).Returns(dtos);

        // Act
        var result = await _handler.Handle(
            new GetUsersQuery(1, 20, null, null),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Items[0].CanModify.Should().BeTrue();
    }

    private static UserListResponse CreateDto(
        Guid id,
        string username,
        bool isSuperAdmin,
        bool isProtected,
        bool canModify,
        string? tenantId = null
    ) =>
        new(
            Id: id.ToString(),
            Username: username,
            FirstName: "Test",
            LastName: "User",
            PhoneNumber: null,
            Email: $"{username}@example.com",
            ProfileImageUrl: null,
            IsActive: true,
            LastLoginAt: null,
            CreatedAt: DateTime.UtcNow,
            TenantId: tenantId,
            TenantName: tenantId != null ? "Test Tenant" : null,
            IsSuperAdmin: isSuperAdmin,
            RoleNamesEn: ["Role"],
            RoleNamesAr: ["دور"],
            GroupNamesEn: [],
            GroupNamesAr: [],
            Notes: null,
            CanModify: canModify,
            IsAccountActivated: true,
            MustChangePassword: false,
            IsProtected: isProtected
        );
}
