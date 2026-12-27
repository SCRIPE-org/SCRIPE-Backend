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

public sealed class GetUsersQueryHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly GetUsersQueryHandler _handler;

    public GetUsersQueryHandlerTests()
    {
        _handler = new GetUsersQueryHandler(_userRepository, _dataScopeService, _mapper);
    }

    [Fact]
    public async Task Handle_ProtectedUser_CannotBeModified()
    {
        // Arrange
        var protectedUser = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "superadmin",
            IsProtected = true,
            IsSuperUser = true,
            TenantId = null,
        };
        var entities = new List<global::Identity.Domain.Entities.User> { protectedUser };

        _dataScopeService
            .GetAccessibleTenantIdsAsync("users.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        _userRepository
            .GetPagedAsync(1, 20, null, null, null, false, Arg.Any<CancellationToken>())
            .Returns((entities, 1));

        var dtos = new List<UserListResponse>
        {
            CreateDto(
                protectedUser.Id,
                protectedUser.Username,
                isSuperUser: true,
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
    public async Task Handle_SystemSuperUser_WhenLastInScope_CannotBeModified()
    {
        // Arrange
        var superUser = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "superadmin",
            IsProtected = false,
            IsSuperUser = true,
            TenantId = null,
        };
        var entities = new List<global::Identity.Domain.Entities.User> { superUser };

        _dataScopeService
            .GetAccessibleTenantIdsAsync("users.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        _userRepository
            .GetPagedAsync(1, 20, null, null, null, false, Arg.Any<CancellationToken>())
            .Returns((entities, 1));

        _userRepository.CountSystemUsersAsync(Arg.Any<CancellationToken>()).Returns(1);

        var dtos = new List<UserListResponse>
        {
            CreateDto(
                superUser.Id,
                superUser.Username,
                isSuperUser: true,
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
    public async Task Handle_SystemOperatorOrAuditor_EvenWhenSystemUserCountIsOne_CanBeModified()
    {
        // Arrange
        var opsUser = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "opsuser",
            IsProtected = false,
            IsSuperUser = false,
            TenantId = null,
        };
        var entities = new List<global::Identity.Domain.Entities.User> { opsUser };

        _dataScopeService
            .GetAccessibleTenantIdsAsync("users.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        _userRepository
            .GetPagedAsync(1, 20, null, null, null, false, Arg.Any<CancellationToken>())
            .Returns((entities, 1));

        _userRepository.CountSystemUsersAsync(Arg.Any<CancellationToken>()).Returns(1);

        var dtos = new List<UserListResponse>
        {
            CreateDto(
                opsUser.Id,
                opsUser.Username,
                isSuperUser: false,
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
    public async Task Handle_TenantUser_WhenMultipleUsersInTenant_CanBeModified()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var assistantUser = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "assistant.user",
            IsProtected = false,
            IsSuperUser = false,
            TenantId = tenantId,
        };
        var entities = new List<global::Identity.Domain.Entities.User> { assistantUser };

        _dataScopeService
            .GetAccessibleTenantIdsAsync("users.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        _userRepository
            .GetPagedAsync(1, 20, null, null, null, false, Arg.Any<CancellationToken>())
            .Returns((entities, 1));

        _userRepository.CountByTenantIdAsync(tenantId, Arg.Any<CancellationToken>()).Returns(3);

        var dtos = new List<UserListResponse>
        {
            CreateDto(
                assistantUser.Id,
                assistantUser.Username,
                isSuperUser: false,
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
        bool isSuperUser,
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
            IsSuperUser: isSuperUser,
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
