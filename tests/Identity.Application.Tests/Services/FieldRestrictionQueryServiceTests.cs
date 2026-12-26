using AstraFlow.Assertions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Services;

/// <summary>
/// Tier 1 field-level security, slice 4 (pre-plan ruling R6), the Identity side of the
/// cross-module contract. CustomFields' Create/UpdateCustomFieldCommandHandler call this
/// before allowing a field to become required, to reject the combination if any role or
/// group -- anywhere, not merely the caller's own -- already restricts that key.
///
/// Deliberately GLOBAL, not caller-scoped: the admin editing the field definition is
/// almost never the same admin who holds the restricting role or group, so a lookup
/// scoped to the current caller would miss the exact configuration this guard exists to
/// prevent. Both cases below cover the union side of that: a role restriction alone, a
/// group restriction alone, and the union of both together.
/// </summary>
public sealed class FieldRestrictionQueryServiceTests
{
    private const string Resource = "person-profiles";

    private readonly IRolePermissionRepository _rolePermissions =
        Substitute.For<IRolePermissionRepository>();
    private readonly IUserGroupRepository _userGroups = Substitute.For<IUserGroupRepository>();

    private FieldRestrictionQueryService Build() => new(_rolePermissions, _userGroups);

    private static RolePermission RolePermissionWith(string json) =>
        new()
        {
            Id = Guid.NewGuid(),
            RoleId = Guid.NewGuid(),
            PermissionId = Guid.NewGuid(),
            RestrictedFieldsJson = json,
        };

    private static UserGroupRestriction GroupRestrictionWith(string json) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserGroupId = Guid.NewGuid(),
            PermissionCode = Resource,
            RestrictedFieldsJson = json,
        };

    private void NoRolePermissions() =>
        _rolePermissions
            .GetActiveWithRestrictedFieldsByResourceAsync(
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<RolePermission>());

    private void NoGroupRestrictions() =>
        _userGroups
            .GetActiveRestrictionsByResourceAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new List<UserGroupRestriction>());

    [Fact]
    public async Task GetFieldsRestrictedByAnyoneAsync_ShouldReturnRoleLevelRestrictions()
    {
        _rolePermissions
            .GetActiveWithRestrictedFieldsByResourceAsync(Resource, Arg.Any<CancellationToken>())
            .Returns(new List<RolePermission> { RolePermissionWith("""["salary","ssn"]""") });
        NoGroupRestrictions();

        var result = await Build()
            .GetFieldsRestrictedByAnyoneAsync(Resource, CancellationToken.None);

        result.Should().BeEquivalentTo("salary", "ssn");
    }

    [Fact]
    public async Task GetFieldsRestrictedByAnyoneAsync_ShouldReturnGroupLevelRestrictions()
    {
        NoRolePermissions();
        _userGroups
            .GetActiveRestrictionsByResourceAsync(Resource, Arg.Any<CancellationToken>())
            .Returns(new List<UserGroupRestriction> { GroupRestrictionWith("""["nationalId"]""") });

        var result = await Build()
            .GetFieldsRestrictedByAnyoneAsync(Resource, CancellationToken.None);

        // Pass an explicit sequence so AstraFlow.Assertions selects its collection
        // overload instead of treating the lone string as an object-graph expectation.
        result.Should().BeEquivalentTo(new[] { "nationalId" });
    }

    [Fact]
    public async Task GetFieldsRestrictedByAnyoneAsync_ShouldUnionRoleAndGroupRestrictions()
    {
        // The two mechanisms union in the token-generation merge (never override or
        // reduce -- see AdminSecurityService), and this global check must reproduce
        // that union, not pick one source: a field restricted only at the group level
        // is just as real a conflict for R6 as one restricted at the role level.
        _rolePermissions
            .GetActiveWithRestrictedFieldsByResourceAsync(Resource, Arg.Any<CancellationToken>())
            .Returns(new List<RolePermission> { RolePermissionWith("""["salary"]""") });
        _userGroups
            .GetActiveRestrictionsByResourceAsync(Resource, Arg.Any<CancellationToken>())
            .Returns(new List<UserGroupRestriction> { GroupRestrictionWith("""["nationalId"]""") });

        var result = await Build()
            .GetFieldsRestrictedByAnyoneAsync(Resource, CancellationToken.None);

        result.Should().BeEquivalentTo("salary", "nationalId");
    }

    [Fact]
    public async Task GetFieldsRestrictedByAnyoneAsync_ShouldDeduplicateAcrossMultipleRolesAndGroups()
    {
        _rolePermissions
            .GetActiveWithRestrictedFieldsByResourceAsync(Resource, Arg.Any<CancellationToken>())
            .Returns(
                new List<RolePermission>
                {
                    RolePermissionWith("""["salary"]"""),
                    RolePermissionWith("""["salary","notes"]"""),
                }
            );
        _userGroups
            .GetActiveRestrictionsByResourceAsync(Resource, Arg.Any<CancellationToken>())
            .Returns(new List<UserGroupRestriction> { GroupRestrictionWith("""["salary"]""") });

        var result = await Build()
            .GetFieldsRestrictedByAnyoneAsync(Resource, CancellationToken.None);

        result.Should().BeEquivalentTo("salary", "notes");
    }

    [Fact]
    public async Task GetFieldsRestrictedByAnyoneAsync_ShouldMatchCaseInsensitively()
    {
        _rolePermissions
            .GetActiveWithRestrictedFieldsByResourceAsync(Resource, Arg.Any<CancellationToken>())
            .Returns(new List<RolePermission> { RolePermissionWith("""["Salary"]""") });
        NoGroupRestrictions();

        var result = await Build()
            .GetFieldsRestrictedByAnyoneAsync(Resource, CancellationToken.None);

        result.Contains("salary").Should().BeTrue();
        result.Contains("SALARY").Should().BeTrue();
    }

    [Fact]
    public async Task GetFieldsRestrictedByAnyoneAsync_ShouldBeEmpty_WhenNothingRestrictsThisResource()
    {
        NoRolePermissions();
        NoGroupRestrictions();

        var result = await Build()
            .GetFieldsRestrictedByAnyoneAsync(Resource, CancellationToken.None);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetFieldsRestrictedByAnyoneAsync_ShouldIgnoreMalformedJson_RatherThanThrow()
    {
        // A hand-typed free-text field list stored as JSON can in principle be
        // corrupted (a bad migration, a manual DB edit); this must degrade to "no
        // restriction from this row" rather than fail the whole cross-module query
        // and block every legitimate required-field edit on the resource.
        _rolePermissions
            .GetActiveWithRestrictedFieldsByResourceAsync(Resource, Arg.Any<CancellationToken>())
            .Returns(new List<RolePermission> { RolePermissionWith("not valid json") });
        NoGroupRestrictions();

        var result = await Build()
            .GetFieldsRestrictedByAnyoneAsync(Resource, CancellationToken.None);

        result.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task GetFieldsRestrictedByAnyoneAsync_ShouldBeEmpty_ForABlankResource(
        string? resource
    )
    {
        var result = await Build()
            .GetFieldsRestrictedByAnyoneAsync(resource!, CancellationToken.None);

        result.Should().BeEmpty();
        await _rolePermissions
            .DidNotReceiveWithAnyArgs()
            .GetActiveWithRestrictedFieldsByResourceAsync(default!, default);
        await _userGroups
            .DidNotReceiveWithAnyArgs()
            .GetActiveRestrictionsByResourceAsync(default!, default);
    }
}
