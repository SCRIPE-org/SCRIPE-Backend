
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Core.Application.Settings;
using FluentAssertions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class CreateAdminCommandHandlerTests
{
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
    private readonly IUserGroupRepository _userGroupRepository =
        Substitute.For<IUserGroupRepository>();
    private readonly ITenantRepository _tenantRepository = Substitute.For<ITenantRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ITenantPasswordValidator _passwordValidator =
        Substitute.For<ITenantPasswordValidator>();
    private readonly ITenantQuotaService _quotaService = Substitute.For<ITenantQuotaService>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ITenantUrlResolver _urlResolver = Substitute.For<ITenantUrlResolver>();
    private readonly ILogger<CreateAdminCommandHandler> _logger =
        Substitute.For<ILogger<CreateAdminCommandHandler>>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    public CreateAdminCommandHandlerTests()
    {
        _emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(_emailSender);
    }

    [Fact]
    public async Task Handle_ShouldBatchValidateRolesAndGroupsAndCollapseDuplicateAssignments()
    {
        var roleId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var groupId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        Admin? createdAdmin = null;
        IReadOnlyList<Guid>? requestedRoleIds = null;
        IReadOnlyList<Guid>? requestedGroupIds = null;

        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.TryDecrypt("group-token").Returns(groupId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("admin-token");
        _passwordHasher.Hash("P@ssw0rd!").Returns("hashed-password");
        _passwordValidator.ValidateAsync("P@ssw0rd!", null, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _adminRepository.UsernameExistsAsync("system_admin", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _adminRepository.GetByEmailAsync("admin@example.test", null, Arg.Any<CancellationToken>())
            .Returns((Admin?)null);
        // request.TenantId defaults to null (system-level admin) in this test, so the
        // referenced role/group must also be global (TenantId = null) to pass the new
        // RoleAssignabilityGuard tenant-compatibility check.
        _roleRepository
            .GetByIdsAsync(
                Arg.Do<IEnumerable<Guid>>(ids => requestedRoleIds = ids.ToArray()),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<Role> { new() { Id = roleId, Code = "SOME_ROLE", TenantId = null } });
        _userGroupRepository
            .GetByIdAsync(groupId, Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                requestedGroupIds = new[] { call.Arg<Guid>() };
                return new Identity.Domain.Entities.UserGroup { Id = groupId, TenantId = null, NameEn = "G", NameAr = "G" };
            });
        _adminRepository
            .AddAsync(
                Arg.Do<Admin>(admin => createdAdmin = admin),
                Arg.Any<CancellationToken>()
            )
            .Returns(call => Task.FromResult(call.Arg<Admin>()));
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<Result<string>>>>()
                    .Invoke(CancellationToken.None)
            );

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateAdminCommand(
                Username: "admin",
                Password: "P@ssw0rd!",
                FirstName: "Ada",
                LastName: "Lovelace",
                PhoneNumber: null,
                Email: "admin@example.test",
                Notes: null,
                RoleIds: ["role-token", "role-token"],
                UserGroupIds: ["group-token", "group-token"],
                SendSetupEmail: false
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("admin-token");
        requestedRoleIds.Should().BeEquivalentTo(new[] { roleId });
        requestedGroupIds.Should().BeEquivalentTo(new[] { groupId });
        createdAdmin.Should().NotBeNull();
        createdAdmin!.AdminRoles.Should().ContainSingle();
        createdAdmin.AdminRoles.Single().RoleId.Should().Be(roleId);
        createdAdmin.AdminUserGroups.Should().ContainSingle();
        createdAdmin.AdminUserGroups.Single().UserGroupId.Should().Be(groupId);
    }

    /// <summary>
    /// Direct admin-role assignment during creation had no protection at all: SYSTEM_SUPER_ADMIN
    /// has TenantId=null, so it always resolves as "existing" through the ambient tenant filter
    /// regardless of the caller's own scope, and the handler never checked the role's Code.
    /// </summary>
    [Fact]
    public async Task Handle_SystemSuperAdminRoleId_Rejected_AdminNotCreated()
    {
        var roleId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _passwordHasher.Hash("P@ssw0rd!").Returns("hashed-password");
        _passwordValidator.ValidateAsync("P@ssw0rd!", null, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _adminRepository.UsernameExistsAsync("system_admin", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role> { new() { Id = roleId, Code = "SYSTEM_SUPER_ADMIN", TenantId = null } });

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateAdminCommand(
                Username: "admin",
                Password: "P@ssw0rd!",
                FirstName: "Ada",
                LastName: "Lovelace",
                PhoneNumber: null,
                Email: null,
                Notes: null,
                RoleIds: ["role-token"],
                UserGroupIds: null,
                SendSetupEmail: false
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse("SYSTEM_SUPER_ADMIN must never be assignable via admin creation");
        await _adminRepository.DidNotReceive().AddAsync(Arg.Any<Admin>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RoleBelongsToDifferentTenant_Rejected_AdminNotCreated()
    {
        var tenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var roleId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.TryDecrypt("tenant-token").Returns(tenantId);
        _passwordHasher.Hash("P@ssw0rd!").Returns("hashed-password");
        _passwordValidator.ValidateAsync("P@ssw0rd!", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _adminRepository.UsernameExistsAsync(Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(false);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role> { new() { Id = roleId, Code = "TENANT_ROLE", TenantId = foreignTenantId } });

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateAdminCommand(
                Username: "admin",
                Password: "P@ssw0rd!",
                FirstName: "Ada",
                LastName: "Lovelace",
                PhoneNumber: null,
                Email: null,
                Notes: null,
                RoleIds: ["role-token"],
                UserGroupIds: null,
                TenantId: tenantId,
                SendSetupEmail: false
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse("a role belonging to a different tenant must not be assignable to this new admin");
        await _adminRepository.DidNotReceive().AddAsync(Arg.Any<Admin>(), Arg.Any<CancellationToken>());
    }

    private CreateAdminCommandHandler CreateHandler()
    {
        return new CreateAdminCommandHandler(
            _adminRepository,
            _roleRepository,
            _userGroupRepository,
            _tenantRepository,
            _passwordHasher,
            _idEncryption,
            _unitOfWork,
            _passwordValidator,
            _quotaService,
            _dataScopeService,
            _currentUser,
            _emailSender,
            _urlResolver,
            Microsoft.Extensions.Options.Options.Create(new TenancySettings()),
            _logger,
            _localizer
        );
    }
}
