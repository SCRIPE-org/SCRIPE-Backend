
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
        _roleRepository
            .GetExistingIdsAsync(
                Arg.Do<IEnumerable<Guid>>(ids => requestedRoleIds = ids.ToArray()),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { roleId });
        _userGroupRepository
            .GetExistingIdsAsync(
                Arg.Do<IEnumerable<Guid>>(ids => requestedGroupIds = ids.ToArray()),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { groupId });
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
        await _roleRepository.DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _userGroupRepository.DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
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
