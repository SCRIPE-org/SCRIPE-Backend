using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.UserGroup;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// No test file existed for this handler before Tier 1 slice 4. Covers the handler's
/// existing behaviour (decrypt/not-found gates, persistence delegation) alongside the
/// new guard this slice adds -- ruling R6's GROUP-RESTRICTION half: group restrictions
/// UNION with role restrictions and never override or reduce them, so a required field
/// left unguarded on this path is exactly as reachable as leaving the role path
/// unguarded (see AssignPermissionsToRoleCommandHandlerTests' equivalent block).
/// </summary>
public sealed class SetGroupRestrictionsCommandHandlerTests
{
    private readonly IUserGroupRepository _repo = Substitute.For<IUserGroupRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICustomFieldRequiredFieldsQuery _requiredFields =
        Substitute.For<ICustomFieldRequiredFieldsQuery>();

    public SetGroupRestrictionsCommandHandlerTests()
    {
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.HasPermissionForTenant(Arg.Any<string>(), Arg.Any<Guid?>()).Returns(true);
    }

    private SetGroupRestrictionsCommandHandler CreateHandler() =>
        new(_repo, _idEncryption, _currentUser, _l, _requiredFields);

    private static UserGroup SomeGroup(Guid id) =>
        new()
        {
            Id = id,
            NameEn = "HR",
            NameAr = "الموارد البشرية",
            Code = "HR",
        };

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenTheGroupIdDoesNotDecrypt()
    {
        _idEncryption.TryDecrypt("bad-token").Returns((Guid?)null);

        var result = await CreateHandler()
            .Handle(new SetGroupRestrictionsCommand("bad-token", []), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTheGroupDoesNotExist()
    {
        var groupId = Guid.NewGuid();
        _idEncryption.TryDecrypt("group-token").Returns(groupId);
        _repo.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns((UserGroup?)null);

        var result = await CreateHandler()
            .Handle(new SetGroupRestrictionsCommand("group-token", []), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldPersistTheRestrictions_WhenNothingConflicts()
    {
        var groupId = Guid.NewGuid();
        _idEncryption.TryDecrypt("group-token").Returns(groupId);
        _repo.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(SomeGroup(groupId));
        _requiredFields
            .GetRequiredFieldKeysAsync("employees", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        IEnumerable<UserGroupRestriction>? persisted = null;
        await _repo.SetRestrictionsAsync(
            groupId,
            Arg.Do<IEnumerable<UserGroupRestriction>>(r => persisted = r),
            Arg.Any<CancellationToken>()
        );

        var result = await CreateHandler()
            .Handle(
                new SetGroupRestrictionsCommand(
                    "group-token",
                    [new GroupRestrictionInput("employees", ["salary"])]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        persisted.Should().ContainSingle(r => r.PermissionCode == "employees");
    }

    // -- Tier 1 field-level security, ruling R6, the GROUP-RESTRICTION half (slice 4) --

    [Fact]
    public async Task Handle_ShouldReject_WhenARestrictedFieldIsCurrentlyRequired()
    {
        var groupId = Guid.NewGuid();
        _idEncryption.TryDecrypt("group-token").Returns(groupId);
        _repo.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(SomeGroup(groupId));
        _requiredFields
            .GetRequiredFieldKeysAsync("employees", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "nationalId" });

        var result = await CreateHandler()
            .Handle(
                new SetGroupRestrictionsCommand(
                    "group-token",
                    [new GroupRestrictionInput("employees", ["nationalId"])]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _repo.DidNotReceiveWithAnyArgs().SetRestrictionsAsync(default, default!, default);
    }

    [Fact]
    public async Task Handle_ShouldNormalizeADottedPermissionCode_ToItsResource()
    {
        // PermissionCode may arrive as a bare resource or a full "resource.action" code
        // (both shapes are stored in this table); the guard must resolve the SAME
        // resource the merge logic already normalizes to, or a dotted code would slip
        // past the check that a bare one catches.
        var groupId = Guid.NewGuid();
        _idEncryption.TryDecrypt("group-token").Returns(groupId);
        _repo.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(SomeGroup(groupId));
        _requiredFields
            .GetRequiredFieldKeysAsync("employees", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "nationalId" });

        var result = await CreateHandler()
            .Handle(
                new SetGroupRestrictionsCommand(
                    "group-token",
                    [new GroupRestrictionInput("employees.view", ["nationalId"])]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _requiredFields
            .Received(1)
            .GetRequiredFieldKeysAsync("employees", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectEmptyRestrictedFields_WithoutCheckingRequiredFields()
    {
        var groupId = Guid.NewGuid();
        _idEncryption.TryDecrypt("group-token").Returns(groupId);
        _repo.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(SomeGroup(groupId));

        var result = await CreateHandler()
            .Handle(
                new SetGroupRestrictionsCommand(
                    "group-token",
                    [new GroupRestrictionInput("employees", [])]
                ),
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _requiredFields
            .DidNotReceiveWithAnyArgs()
            .GetRequiredFieldKeysAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldCheckEveryRestrictionIndependently_AndRejectOnTheFirstConflict()
    {
        var groupId = Guid.NewGuid();
        _idEncryption.TryDecrypt("group-token").Returns(groupId);
        _repo.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(SomeGroup(groupId));
        _requiredFields
            .GetRequiredFieldKeysAsync("employees", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        _requiredFields
            .GetRequiredFieldKeysAsync("admins", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "notes" });

        var result = await CreateHandler()
            .Handle(
                new SetGroupRestrictionsCommand(
                    "group-token",
                    [
                        new GroupRestrictionInput("employees", ["salary"]),
                        new GroupRestrictionInput("admins", ["notes"]),
                    ]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _repo.DidNotReceiveWithAnyArgs().SetRestrictionsAsync(default, default!, default);
    }

    [Theory]
    [InlineData("crm.opportunities.export")]
    [InlineData("crm.opportunities")]
    public async Task Handle_ShouldExtractMultiSegmentResource_WithoutTruncatingAtFirstDot(
        string permissionCode
    )
    {
        var groupId = Guid.NewGuid();
        _idEncryption.TryDecrypt("group-token").Returns(groupId);
        _repo.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(SomeGroup(groupId));
        _requiredFields
            .GetRequiredFieldKeysAsync("crm.opportunities", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "estimatedValue" });

        var result = await CreateHandler()
            .Handle(
                new SetGroupRestrictionsCommand(
                    "group-token",
                    [new GroupRestrictionInput(permissionCode, ["estimatedValue"])]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _requiredFields
            .Received(1)
            .GetRequiredFieldKeysAsync("crm.opportunities", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldResolveMultiSegmentResource_FromOptionalPermissionCatalog()
    {
        var groupId = Guid.NewGuid();
        _idEncryption.TryDecrypt("group-token").Returns(groupId);
        _repo.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(SomeGroup(groupId));

        var permRepo = Substitute.For<IPermissionRepository>();
        permRepo
            .GetFilteredAsync(null, null, Arg.Any<CancellationToken>())
            .Returns(
                [
                    new Permission
                    {
                        Id = Guid.NewGuid(),
                        Resource = "custom-fields.values",
                        Action = "view",
                        NameEn = "View",
                        Category = "CustomFields",
                    },
                ]
            );
        _requiredFields
            .GetRequiredFieldKeysAsync("custom-fields.values", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "value" });

        var handler = new SetGroupRestrictionsCommandHandler(
            _repo,
            _idEncryption,
            _currentUser,
            _l,
            _requiredFields,
            permissionRepository: permRepo
        );

        var result = await handler.Handle(
            new SetGroupRestrictionsCommand(
                "group-token",
                [new GroupRestrictionInput("custom-fields.values", ["value"])]
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _requiredFields
            .Received(1)
            .GetRequiredFieldKeysAsync("custom-fields.values", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectActiveGroupMember_AndAllowSoftDeletedMembership()
    {
        var groupId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        _idEncryption.TryDecrypt("group-token").Returns(groupId);

        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.Id.Returns(memberId);

        var group = SomeGroup(groupId);
        group.AdminUserGroups.Add(
            new AdminUserGroup
            {
                Id = Guid.NewGuid(),
                AdminId = memberId,
                UserGroupId = groupId,
                IsDeleted = false,
            }
        );
        _repo.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);
        _repo.GetByIdWithDetailsAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);

        var denied = await CreateHandler()
            .Handle(new SetGroupRestrictionsCommand("group-token", []), CancellationToken.None);

        denied.IsFailure.Should().BeTrue();
        denied.Error.Type.Should().Be(ErrorType.Forbidden);

        group.AdminUserGroups.First().IsDeleted = true;
        var allowed = await CreateHandler()
            .Handle(new SetGroupRestrictionsCommand("group-token", []), CancellationToken.None);

        allowed.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_UnauthorizedTenantCaller_ReturnsNotFoundBeforeRowVersionConcurrencyCheck()
    {
        var groupId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        _idEncryption.TryDecrypt("group-token").Returns(groupId);

        var group = SomeGroup(groupId);
        group.TenantId = foreignTenantId;
        typeof(UserGroup).GetProperty(nameof(UserGroup.RowVersion))?.SetValue(
            group,
            new byte[] { 1, 2, 3, 4 }
        );
        _repo.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);

        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser
            .HasPermissionForTenant("user_groups.update", foreignTenantId)
            .Returns(false);

        var cmd = new SetGroupRestrictionsCommand("group-token", [])
        {
            RowVersion = [9, 9, 9, 9],
        };

        var result = await CreateHandler().Handle(cmd, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repo.DidNotReceiveWithAnyArgs().SetRestrictionsAsync(default, default!, default);
    }
}
