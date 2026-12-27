using AstraFlow.Assertions;
using Core.Application.Abstractions;
using CustomFields.Application.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CustomFields.Application.Tests.Services;

/// <summary>
/// Tier 1 field-level security, slice 1 (pre-plan rulings R1, R4).
///
/// This is the control every later slice depends on, and per R4 it lives in the
/// Application layer precisely so a unit test can drive it: P-7 records that no
/// integration test in this repo exercises the ASP.NET authorization pipeline, so a guard
/// placed in middleware could not be proven by anything runnable here.
///
/// The cases below pin four properties that each have a failure mode worth naming:
///
///  1. The lookup is keyed on the OWNER entity type's permission resource, never on
///     "custom-fields". Getting this wrong is not a smaller feature -- it is the read-around
///     that made the whole mechanism miss custom fields in the first place.
///  2. Matching is case-insensitive, because the source is a hand-typed free-text tag input
///     and the shipped middleware compares with OrdinalIgnoreCase. A case-sensitive
///     resolver would hide a field in the table and show it in the form depending on
///     capitalisation.
///  3. The system-protected admin is exempt -- the same exemption the middleware makes, not
///     a new one.
///  4. An unrecognised resource fails OPEN, deliberately, and that decision is asserted so
///     it cannot be "tightened" later without someone reading why. Failing closed would
///     blank every custom field on any entity type whose resource string was mistyped.
/// </summary>
public sealed class CustomFieldRestrictionResolverTests
{
    private const string HostResource = "person-profiles";

    [Theory]
    [InlineData("compliance_data_inventory", "ComplianceDataInventory")]
    [InlineData("compliance_data_inventory", "compliance")]
    [InlineData("compliance_dsr", "ComplianceDSR")]
    public async Task ComplianceFields_ShouldPreserveHiddenSiblingsAcrossPolicyKeys(
        string resource,
        string alias
    )
    {
        var snapshot = new Dictionary<string, List<string>>
        {
            [resource] = ["privateCode"],
            [alias] = ["AuditNote", "cf:internalReview"],
            [HostResource] = ["visible"],
        };
        var resolver = Build(snapshot);

        var keys = resolver.GetRestrictedKeys(resource);
        keys.Contains("auditNote").Should().BeTrue();
        keys.Contains("internalReview").Should().BeTrue();
        keys.Contains("privateCode").Should().BeTrue();
        keys.Contains("visible").Should().BeFalse();
        resolver.IsRestricted(HostResource, "auditNote").Should().BeFalse();
        var strict = await resolver.ResolveStrictAsync(resource);
        strict.IsAvailable.Should().BeTrue();
        strict.RestrictedKeys.Should().BeEquivalentTo(keys);
        snapshot[resource].Should().BeEquivalentTo(new[] { "privateCode" });
    }

    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    [Theory]
    [InlineData("compliance_data_inventory", "compliancedsr")]
    [InlineData("compliance_dsr", "compliancedatainventory")]
    [InlineData("compliance_retention", "compliance")]
    public void ComplianceFields_ShouldNotTransferAnotherHostsPolicy(string resource, string other)
    {
        var resolver = Build(new Dictionary<string, List<string>> { [other] = ["auditNote"] });
        resolver.IsRestricted(resource, "auditNote").Should().BeFalse();
    }

    [Fact]
    public async Task ResolveStrictAsync_ShouldReportUnavailableWithoutPolicySources()
    {
        var resolver = Build();
        _currentUser.RestrictedFields.Returns((IReadOnlyDictionary<string, List<string>>)null!);
        var strict = await resolver.ResolveStrictAsync("compliance_dsr");
        strict.IsAvailable.Should().BeFalse();
    }

    [Fact]
    public async Task ResolveStrictAsync_ShouldUnionOnlyInventoryPoliciesOnCacheMiss()
    {
        _currentUser.RestrictedFields.Returns((IReadOnlyDictionary<string, List<string>>)null!);
        var query = Substitute.For<IFieldRestrictionQuery>();
        using var cts = new CancellationTokenSource();
        query
            .GetFieldsRestrictedByAnyoneAsync("compliance_data_inventory", cts.Token)
            .Returns(new HashSet<string> { "privateCode" });
        query
            .GetFieldsRestrictedByAnyoneAsync("compliancedatainventory", cts.Token)
            .Returns(new HashSet<string> { " CF:auditNote " });
        query
            .GetFieldsRestrictedByAnyoneAsync("compliance", cts.Token)
            .Returns(new HashSet<string> { "review" });
        var resolver = new CustomFieldRestrictionResolver(
            _currentUser,
            NullLogger<CustomFieldRestrictionResolver>.Instance,
            query
        );

        var strict = await resolver.ResolveStrictAsync("compliance_data_inventory", cts.Token);
        strict.IsAvailable.Should().BeTrue();
        strict
            .RestrictedKeys.Should()
            .BeEquivalentTo(new[] { "privateCode", "auditNote", "review" });
        await query
            .DidNotReceive()
            .GetFieldsRestrictedByAnyoneAsync("compliancedsr", Arg.Any<CancellationToken>());
    }

    private CustomFieldRestrictionResolver Build(
        Dictionary<string, List<string>>? restrictedFields = null,
        bool isSystemProtectedAdmin = false
    )
    {
        _currentUser.IsSystemProtectedAdmin.Returns(isSystemProtectedAdmin);
        _currentUser.RestrictedFields.Returns(
            restrictedFields ?? new Dictionary<string, List<string>>()
        );
        return new CustomFieldRestrictionResolver(
            _currentUser,
            NullLogger<CustomFieldRestrictionResolver>.Instance
        );
    }

    [Fact]
    public void GetRestrictedKeys_ShouldReturnTheResourcesOwnRestrictedFields()
    {
        var resolver = Build(
            new Dictionary<string, List<string>>
            {
                [HostResource] = new() { "salary", "nationalId" },
            }
        );

        resolver.GetRestrictedKeys(HostResource).Should().BeEquivalentTo("salary", "nationalId");
    }

    [Fact]
    public void GetRestrictedKeys_ShouldNotLeakOneResourcesRestrictionsIntoAnother()
    {
        var resolver = Build(
            new Dictionary<string, List<string>>
            {
                ["users"] = new() { "salary" },
                [HostResource] = new() { "nationalId" },
            }
        );

        // A restriction on `admins` must not hide `salary` on person-profiles. The shipped
        // response middleware nulls any property with a matching name ANYWHERE in the
        // response tree, so it cannot make this distinction; a typed, resource-scoped
        // lookup is precise by construction, and this case is what pins that difference.
        resolver
            .GetRestrictedKeys(HostResource)
            .Should()
            .BeEquivalentTo(new[] { "nationalId" });
        resolver.IsRestricted(HostResource, "salary").Should().BeFalse();
    }

    [Fact]
    public void GetRestrictedKeys_ShouldIgnoreCase_BecauseTheNamesAreHandTypedByAnAdmin()
    {
        var resolver = Build(
            new Dictionary<string, List<string>> { [HostResource] = new() { "Salary" } }
        );

        var restricted = resolver.GetRestrictedKeys(HostResource);

        restricted.Contains("salary").Should().BeTrue();
        restricted.Contains("SALARY").Should().BeTrue();
        resolver.IsRestricted(HostResource, "sAlArY").Should().BeTrue();
    }

    [Fact]
    public void GetRestrictedKeys_ShouldBeEmpty_ForTheSystemProtectedAdmin()
    {
        var resolver = Build(
            new Dictionary<string, List<string>> { [HostResource] = new() { "salary" } },
            isSystemProtectedAdmin: true
        );

        resolver.GetRestrictedKeys(HostResource).Should().BeEmpty();
        resolver.IsRestricted(HostResource, "salary").Should().BeFalse();
    }

    [Fact]
    public void GetRestrictedKeys_ShouldBeEmpty_WhenTheResourceHasNoEntry()
    {
        var resolver = Build(
            new Dictionary<string, List<string>> { ["users"] = new() { "salary" } }
        );

        // Fail-open on an unknown resource, asserted deliberately: the alternative blanks
        // every custom field on any entity type whose resource string is mistyped, and
        // presents that blackout as security. Write-path enforcement is where the polarity
        // inverts (ruling R5).
        resolver.GetRestrictedKeys("no-such-resource").Should().BeEmpty();
    }

    [Fact]
    public void GetRestrictedKeys_ShouldBeEmpty_WhenNothingIsConfiguredAtAll()
    {
        Build().GetRestrictedKeys(HostResource).Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void GetRestrictedKeys_ShouldBeEmpty_ForABlankResource(string? resource)
    {
        var resolver = Build(
            new Dictionary<string, List<string>> { [HostResource] = new() { "salary" } }
        );

        resolver.GetRestrictedKeys(resource!).Should().BeEmpty();
    }

    [Fact]
    public void GetRestrictedKeys_ShouldBeEmpty_WhenTheConfigurationIsUnavailable()
    {
        // Reachable, not theoretical: CurrentUserService returns the permission cache's
        // result directly (`_cachedRestrictedFields ??= _permissionCache…` with no
        // null-coalesce), so a cache failure surfaces as null rather than as an exception.
        //
        // Pinned as "no restrictions" on purpose, matching the shipped response middleware,
        // which reads the same property and applies nothing. The two tiers must agree: one
        // failing closed while the other failed open would hide a field on one surface and
        // show it on another during the same outage. The resolver logs a warning so the
        // state is observable rather than silent. Whether the PRODUCT should fail closed on
        // a cache outage is an availability decision above this class's pay grade, recorded
        // in SCRIPE_FieldLevelSecurity_Write_Path_Finding.md.
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.RestrictedFields.Returns((IReadOnlyDictionary<string, List<string>>)null!);
        var resolver = new CustomFieldRestrictionResolver(
            _currentUser,
            NullLogger<CustomFieldRestrictionResolver>.Instance
        );

        resolver.GetRestrictedKeys(HostResource).Should().BeEmpty();
        resolver.IsRestricted(HostResource, "salary").Should().BeFalse();
    }

    [Fact]
    public void GetRestrictedKeys_ShouldBeEmpty_WhenTheResourcesListIsPresentButEmpty()
    {
        var resolver = Build(
            new Dictionary<string, List<string>> { [HostResource] = new List<string>() }
        );

        resolver.GetRestrictedKeys(HostResource).Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void IsRestricted_ShouldBeFalse_ForABlankFieldKey(string? fieldKey)
    {
        var resolver = Build(
            new Dictionary<string, List<string>> { [HostResource] = new() { "salary" } }
        );

        // A blank key is not a field, so it is not a restricted field. Asserted because the
        // opposite -- treating blank as restricted -- would make an unrelated bug upstream
        // present as a security block and send someone hunting in the wrong place.
        resolver.IsRestricted(HostResource, fieldKey!).Should().BeFalse();
    }

    [Fact]
    public void IsRestricted_ShouldAgreeWithGetRestrictedKeys_ForEveryConfiguredKey()
    {
        var resolver = Build(
            new Dictionary<string, List<string>>
            {
                [HostResource] = new() { "salary", "nationalId", "notes" },
            }
        );

        // The two entry points must never disagree: one backs the table filter and the
        // other the single-value path, and a divergence would show a field in one surface
        // and hide it in the other.
        foreach (var key in resolver.GetRestrictedKeys(HostResource))
        {
            resolver.IsRestricted(HostResource, key).Should().BeTrue();
        }

        resolver.IsRestricted(HostResource, "firstName").Should().BeFalse();
    }
}
