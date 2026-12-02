using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.UserGroup;
using Identity.Application.Queries.UserGroup;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using RoleEntity = Identity.Domain.Entities.Role;
using UserGroupEntity = Identity.Domain.Entities.UserGroup;

namespace Identity.Application.Tests;

/// <summary>
/// Verifies fail-closed validation in <see cref="SetGroupRolesCommandHandler"/> and
/// <see cref="SetGroupRestrictionsCommandHandler"/> as well as <c>RowVersion</c> projection
/// in <see cref="GetUserGroupByIdQueryHandler"/>.
/// </summary>
public sealed class UserGroupFailClosedAndRowVersionTests
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid GroupId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid CallerId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        return l;
    }

    private static UserGroupEntity CreateGroup(byte[]? rowVersion = null)
    {
        var group = new UserGroupEntity
        {
            Id = GroupId,
            TenantId = TenantId,
            Code = "GRP_OPS",
            NameEn = "Operations",
            NameAr = "العمليات",
            IsActive = true,
        };
        typeof(UserGroupEntity)
            .GetProperty(nameof(UserGroupEntity.RowVersion))!
            .SetValue(group, rowVersion ?? new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
        return group;
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("corrupted-not-a-guid")]
    public async Task SetGroupRoles_FailsClosedWithInvalidId_WhenAnyRoleIdIsBlankOrInvalid(
        string badRoleId
    )
    {
        var validRoleId = Guid.NewGuid();
        var repo = Substitute.For<IUserGroupRepository>();
        repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup());

        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-group").Returns(GroupId);
        enc.TryDecrypt("enc-valid-role").Returns(validRoleId);
        enc.TryDecrypt(badRoleId).Returns((Guid?)null);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.HasPermissionForTenant("user_groups.update", TenantId).Returns(true);

        var handler = new SetGroupRolesCommandHandler(
            repo,
            roleRepo,
            adminRepo,
            currentUser,
            enc,
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new SetGroupRolesCommand("enc-group", ["enc-valid-role", badRoleId]),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await repo.DidNotReceive()
            .SetRolesAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task SetGroupRoles_DeduplicatesEncryptedRoleIds()
    {
        var roleId = Guid.NewGuid();
        var repo = Substitute.For<IUserGroupRepository>();
        repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup());

        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<RoleEntity>
                {
                    new()
                    {
                        Id = roleId,
                        TenantId = TenantId,
                        Code = "OPS",
                        NameEn = "Ops",
                        NameAr = "عمليات",
                        Priority = 50,
                        IsActive = true,
                    },
                }
            );
        var adminRepo = Substitute.For<IAdminRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-group").Returns(GroupId);
        enc.TryDecrypt("enc-role").Returns(roleId);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.HasPermissionForTenant("user_groups.update", TenantId).Returns(true);

        List<Guid>? persisted = null;
        await repo.SetRolesAsync(
            GroupId,
            Arg.Do<IEnumerable<Guid>>(ids => persisted = ids.ToList()),
            Arg.Any<CancellationToken>()
        );

        var handler = new SetGroupRolesCommandHandler(
            repo,
            roleRepo,
            adminRepo,
            currentUser,
            enc,
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new SetGroupRolesCommand("enc-group", ["enc-role", "enc-role"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        persisted.Should().NotBeNull();
        persisted!.Should().Equal([roleId]);
    }

    [Fact]
    public async Task SetGroupRestrictions_RejectsBlankPermissionCode_AndWhitespaceOnlyRestrictedFields()
    {
        var repo = Substitute.For<IUserGroupRepository>();
        repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup());
        repo.GetByIdWithDetailsAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup());

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-group").Returns(GroupId);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.HasPermissionForTenant("user_groups.update", TenantId).Returns(true);

        var requiredFields = Substitute.For<ICustomFieldRequiredFieldsQuery>();
        var handler = new SetGroupRestrictionsCommandHandler(
            repo,
            enc,
            currentUser,
            CreateLocalizer(),
            requiredFields
        );

        var blankCode = await handler.Handle(
            new SetGroupRestrictionsCommand(
                "enc-group",
                [new GroupRestrictionInput("   ", ["salary"])]
            ),
            CancellationToken.None
        );
        blankCode.IsFailure.Should().BeTrue();
        blankCode.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        var emptyFields = await handler.Handle(
            new SetGroupRestrictionsCommand(
                "enc-group",
                [new GroupRestrictionInput("crm.opportunities", [" ", ""])]
            ),
            CancellationToken.None
        );
        emptyFields.IsFailure.Should().BeTrue();
        emptyFields.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        await repo.DidNotReceive()
            .SetRestrictionsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<UserGroupRestriction>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task SetGroupRestrictions_TrimsAndCaseInsensitivelyDeduplicatesBeforePersisting()
    {
        var repo = Substitute.For<IUserGroupRepository>();
        repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup());
        repo.GetByIdWithDetailsAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup());

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-group").Returns(GroupId);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.HasPermissionForTenant("user_groups.update", TenantId).Returns(true);

        var requiredFields = Substitute.For<ICustomFieldRequiredFieldsQuery>();
        requiredFields
            .GetRequiredFieldKeysAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        List<UserGroupRestriction>? saved = null;
        await repo.SetRestrictionsAsync(
            GroupId,
            Arg.Do<IEnumerable<UserGroupRestriction>>(items => saved = items.ToList()),
            Arg.Any<CancellationToken>()
        );

        var handler = new SetGroupRestrictionsCommandHandler(
            repo,
            enc,
            currentUser,
            CreateLocalizer(),
            requiredFields
        );

        var result = await handler.Handle(
            new SetGroupRestrictionsCommand(
                "enc-group",
                [
                    new GroupRestrictionInput(
                        "  crm.opportunities  ",
                        ["  amount ", "AMOUNT", "", "email"]
                    ),
                ]
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        saved.Should().NotBeNull();
        saved!.Should().HaveCount(1);
        saved![0].PermissionCode.Should().Be("crm.opportunities");
        var fields = JsonSerializer.Deserialize<List<string>>(saved![0].RestrictedFieldsJson);
        fields.Should().Equal(["amount", "email"]);
    }

    [Fact]
    public async Task GetUserGroupByIdQueryHandler_ProjectsRowVersion()
    {
        byte[] version = [10, 20, 30, 40, 50, 60, 70, 80];
        var repo = Substitute.For<IUserGroupRepository>();
        repo.GetByIdWithDetailsAsync(GroupId, Arg.Any<CancellationToken>())
            .Returns(CreateGroup(version));

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-group").Returns(GroupId);
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString());

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermissionForTenant("user_groups.view", TenantId).Returns(true);

        var handler = new GetUserGroupByIdQueryHandler(repo, enc, currentUser, CreateLocalizer());

        var result = await handler.Handle(
            new GetUserGroupByIdQuery("enc-group"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.RowVersion.Should().Equal(version);
    }

    [Fact]
    public async Task SetGroupRoles_ReturnsNotFoundBeforeRowVersionCheck_ForCrossTenantCaller()
    {
        var repo = Substitute.For<IUserGroupRepository>();
        repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>())
            .Returns(CreateGroup([1, 2, 3, 4, 5, 6, 7, 8]));

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-group").Returns(GroupId);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.HasPermissionForTenant("user_groups.update", TenantId).Returns(false);

        var handler = new SetGroupRolesCommandHandler(
            repo,
            Substitute.For<IRoleRepository>(),
            Substitute.For<IAdminRepository>(),
            currentUser,
            enc,
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new SetGroupRolesCommand("enc-group", []) { RowVersion = [9, 9, 9, 9, 9, 9, 9, 9] },
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public void SetGroupRolesValidator_AllowsClearingRoles_AndCommandInvalidatesRolesPrefix()
    {
        var validator = new SetGroupRolesCommandValidator();
        var cmd = new SetGroupRolesCommand("enc-group", []);
        validator.Validate(cmd).IsValid.Should().BeTrue();
        cmd.CachePrefixesToInvalidate.Should().Contain("Roles:");
    }
}
