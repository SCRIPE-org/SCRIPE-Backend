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
    public async Task Handle_ShouldNotCheckRequiredFields_ForARestrictionWithNoFields()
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

        result.IsSuccess.Should().BeTrue();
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
}
