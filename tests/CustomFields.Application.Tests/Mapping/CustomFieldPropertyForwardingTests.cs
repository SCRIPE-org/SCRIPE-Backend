using System.Reflection;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Entities;

namespace CustomFields.Application.Tests.Mapping;

/// <summary>
/// Structural pins against a property being added to one side of a hop and silently dropped on the
/// other.
///
/// WHY THIS FILE EXISTS
/// --------------------
/// Two real, shipped bugs, found while wiring Wave 6's classification columns:
///
/// <list type="number">
/// <item>
/// <b><c>OptionsAr</c> was never forwarded from the request to the command.</b> It was added to the
/// request DTO, added to the command, mapped in the handler, exposed on the response — and the
/// controller's <c>new CreateCustomFieldCommand(...)</c> call simply stopped one argument short. Every
/// Arabic option label a user typed was discarded server-side, silently, with the feature otherwise
/// appearing to work.
/// </item>
/// <item>
/// <b><c>CustomFieldMappingRule</c> stopped at <c>ValidatorParam</c>.</b> Any response property after
/// it took its DEFAULT rather than the stored value. For a nullable that reads as "not set"; for
/// <c>IsExportable</c>, whose default is <c>true</c>, it would have reported every field as
/// exportable regardless of what an admin configured — and because the update command replaces every
/// property, the next save would have written that fiction back as truth.
/// </item>
/// </list>
///
/// Both have the same cause: <b>trailing optional positional parameters</b>. Adding one compiles
/// everywhere, so the compiler never points at the call site that needs updating, and a hand-written
/// per-property test only covers the properties someone remembered.
///
/// So these tests are driven by REFLECTION over the types themselves. A property added to the request
/// DTO fails here until it is forwarded, without anyone having to remember to extend a list.
/// </summary>
public sealed class CustomFieldPropertyForwardingTests
{
    /// <summary>
    /// Request properties with no command counterpart, each for a stated reason. Anything not listed
    /// here must be forwarded.
    /// </summary>
    private static readonly Dictionary<string, string> CreateExemptions = new()
    {
        // Nothing today. Kept as the documented escape hatch so a future exemption has to be
        // justified in writing rather than by deleting an assertion.
    };

    private static readonly Dictionary<string, string> UpdateExemptions = new()
    {
        // The command takes a non-nullable bool; the controller resolves `request.IsActive ?? true`.
        // A name-and-type match would fail on the nullability alone, and the coercion is deliberate.
        ["IsActive"] = "Request is bool?; command is bool. Controller resolves the null to true.",
    };

    private static IEnumerable<PropertyInfo> PublicProps(Type t) =>
        t.GetProperties(BindingFlags.Public | BindingFlags.Instance);

    // ── Request → Command ───────────────────────────────────────────────────────────────────────

    [Fact]
    public void CreateCommand_ShouldCarryEveryCreateRequestProperty()
    {
        var commandProps = PublicProps(typeof(CreateCustomFieldCommand))
            .ToDictionary(p => p.Name, p => p.PropertyType);

        var missing = PublicProps(typeof(CreateCustomFieldRequest))
            .Where(p => !CreateExemptions.ContainsKey(p.Name))
            .Where(p => !commandProps.TryGetValue(p.Name, out var type) || type != p.PropertyType)
            .Select(p => $"{p.Name} ({p.PropertyType.Name})")
            .ToList();

        missing
            .Should()
            .BeEmpty(
                "every property a client can send on CreateCustomFieldRequest must exist on the command "
                    + "with the same type, or be listed in CreateExemptions with a reason"
            );
    }

    [Fact]
    public void UpdateCommand_ShouldCarryEveryUpdateRequestProperty()
    {
        var commandProps = PublicProps(typeof(UpdateCustomFieldCommand))
            .ToDictionary(p => p.Name, p => p.PropertyType);

        var missing = PublicProps(typeof(UpdateCustomFieldRequest))
            .Where(p => !UpdateExemptions.ContainsKey(p.Name))
            .Where(p => !commandProps.TryGetValue(p.Name, out var type) || type != p.PropertyType)
            .Select(p => $"{p.Name} ({p.PropertyType.Name})")
            .ToList();

        missing
            .Should()
            .BeEmpty(
                "every property a client can send on UpdateCustomFieldRequest must exist on the command "
                    + "with the same type, or be listed in UpdateExemptions with a reason"
            );
    }

    // ── Entity → Response ───────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Response properties that are NOT read off the <c>CustomField</c> entity, each with its reason.
    ///
    /// <para>
    /// This is the list that matters most. <c>CustomFieldMappingRule</c> builds the response
    /// positionally, so a property it forgets takes its default rather than the stored value — and the
    /// symptom is a plausible-looking wrong answer, not an exception.
    /// </para>
    /// </summary>
    private static readonly Dictionary<string, string> ResponseExemptions = new()
    {
        ["Id"] =
            "Encrypted by SecureIdMapper, so the response type is string while the entity's is Guid.",
        ["FieldGroupId"] =
            "Lives on the FieldDefinition twin. Patched in by GetCustomFieldByIdQueryHandler after the mapping runs; the rule only ever sees the CustomField entity.",
        ["Scope"] =
            "Derived from the TenantId and IsGloballyAvailable source columns, never persisted as an enum.",
        ["IsGlobal"] =
            "Deprecated compatibility projection derived from scope, not a separately mutable property.",
        ["IsInherited"] =
            "Caller-context affordance added by the query handler through ICustomFieldScopePolicy.",
        ["CanManage"] =
            "Caller-context affordance added by the query handler through ICustomFieldScopePolicy.",
    };

    [Fact]
    public void CustomFieldResponse_ShouldOnlyExposePropertiesTheEntityCanSupply()
    {
        // Catches the reverse direction of the mapping-rule bug: a response property with no entity
        // source cannot be populated at all, so it can only ever return its default. Better to be
        // told at build time than to ship a field that is permanently null.
        var entityProps = PublicProps(typeof(CustomField)).Select(p => p.Name).ToHashSet();

        var unsourced = PublicProps(typeof(CustomFieldResponse))
            .Where(p => !ResponseExemptions.ContainsKey(p.Name))
            .Where(p => !entityProps.Contains(p.Name))
            .Select(p => p.Name)
            .ToList();

        unsourced
            .Should()
            .BeEmpty(
                "every CustomFieldResponse property must be readable off the CustomField entity, or be "
                    + "listed in ResponseExemptions saying where it comes from instead"
            );
    }

    [Fact]
    public void ResponseExemptions_ShouldNotNameAPropertyTheEntityActuallyHas()
    {
        // Stops the exemption list becoming the place bugs go to hide. If the entity grows a property
        // that an exemption claims must come from elsewhere, the exemption is now wrong -- and an
        // exemption nobody rechecks is how the mapping rule came to stop at ValidatorParam.
        var entityProps = PublicProps(typeof(CustomField)).Select(p => p.Name).ToHashSet();

        ResponseExemptions
            .Keys.Where(name => name != "Id") // Id genuinely exists on both, with different types.
            .Should()
            .NotIntersectWith(entityProps);
    }

    // ── The two properties this file was written because of ─────────────────────────────────────

    [Fact]
    public void OptionsAr_ShouldBePresentOnEveryHop()
    {
        // Named explicitly, not just covered by the reflection sweep above. This one shipped broken,
        // and a named test says so to whoever reads the file next.
        PublicProps(typeof(CreateCustomFieldRequest))
            .Should()
            .Contain(p => p.Name == "OptionsAr");
        PublicProps(typeof(CreateCustomFieldCommand)).Should().Contain(p => p.Name == "OptionsAr");
        PublicProps(typeof(UpdateCustomFieldRequest)).Should().Contain(p => p.Name == "OptionsAr");
        PublicProps(typeof(UpdateCustomFieldCommand)).Should().Contain(p => p.Name == "OptionsAr");
        PublicProps(typeof(CustomFieldResponse)).Should().Contain(p => p.Name == "OptionsAr");
        PublicProps(typeof(CustomField)).Should().Contain(p => p.Name == "OptionsAr");
    }

    [Fact]
    public void Classification_ShouldBePresentOnEveryHop()
    {
        foreach (var name in new[] { "Sensitivity", "IsExportable" })
        {
            PublicProps(typeof(CreateCustomFieldRequest)).Should().Contain(p => p.Name == name);
            PublicProps(typeof(CreateCustomFieldCommand)).Should().Contain(p => p.Name == name);
            PublicProps(typeof(UpdateCustomFieldRequest)).Should().Contain(p => p.Name == name);
            PublicProps(typeof(UpdateCustomFieldCommand)).Should().Contain(p => p.Name == name);
            PublicProps(typeof(CustomFieldResponse)).Should().Contain(p => p.Name == name);
            PublicProps(typeof(CustomField)).Should().Contain(p => p.Name == name);
        }
    }

    [Fact]
    public void ReferenceTarget_ShouldBePresentOnEveryHop()
    {
        // Named explicitly rather than left to the reflection sweep above, for the reason that sweep's
        // own doc comment gives: a trailing optional positional parameter compiles everywhere, so the
        // compiler never points at the hop that was missed. The failure here would be quiet and
        // specific -- an admin pins a field to Employee, the pin is dropped somewhere between the
        // request and the column, and the field silently keeps accepting references to anything.
        foreach (
            var type in new[]
            {
                typeof(CreateCustomFieldRequest),
                typeof(CreateCustomFieldCommand),
                typeof(UpdateCustomFieldRequest),
                typeof(UpdateCustomFieldCommand),
                typeof(CustomFieldResponse),
                typeof(CustomField),
            }
        )
        {
            PublicProps(type)
                .Should()
                .Contain(
                    p => p.Name == "ReferenceTargetEntityTypeKey",
                    $"{type.Name} must carry the reference target pin"
                );
        }
    }

    [Fact]
    public void ReferenceTarget_ShouldDefaultToUnpinned()
    {
        // Null is "unpinned", and it has to be the default on every surface. Any other default would
        // pin every field that was never configured -- including every reference field created before
        // the column existed, whose next write would then be refused for disagreeing with a constraint
        // nobody set.
        new CustomField()
            .ReferenceTargetEntityTypeKey.Should()
            .BeNull();

        new CreateCustomFieldRequest(
            "staff",
            "k",
            "Label",
            null,
            null,
            null,
            CustomFields.Domain.Enums.CustomFieldValueType.EntityReference,
            false,
            null,
            0
        )
            .ReferenceTargetEntityTypeKey.Should()
            .BeNull();

        new UpdateCustomFieldRequest("Label", null, null, null, false, null, 0, true)
            .ReferenceTargetEntityTypeKey.Should()
            .BeNull();
    }

    [Fact]
    public void IsExportable_ShouldDefaultToTrueOnEverySurfaceThatHasADefault()
    {
        // The default is load-bearing. The FieldDefinition twin column was hardcoded false, which is
        // why an exporter honouring it would have emitted zero columns -- ruling R10's finding.
        // Defaulting to false anywhere on the write path reintroduces it.
        new CreateCustomFieldRequest(
            "staff",
            "k",
            "Label",
            null,
            null,
            null,
            CustomFields.Domain.Enums.CustomFieldValueType.Text,
            false,
            null,
            0
        )
            .IsExportable.Should()
            .BeTrue();

        new UpdateCustomFieldRequest("Label", null, null, null, false, null, 0, true)
            .IsExportable.Should()
            .BeTrue();

        new CustomField().IsExportable.Should().BeTrue();
    }

    [Fact]
    public void Sensitivity_ShouldDefaultToNone()
    {
        // Nothing is classified until someone classifies it. A non-None default would silently label
        // every existing field, and any masking built on it would then behave as though an admin had
        // made a decision they never made.
        new CustomField()
            .Sensitivity.Should()
            .Be(CustomFields.Domain.Enums.FieldSensitivity.None);

        new CreateCustomFieldRequest(
            "staff",
            "k",
            "Label",
            null,
            null,
            null,
            CustomFields.Domain.Enums.CustomFieldValueType.Text,
            false,
            null,
            0
        )
            .Sensitivity.Should()
            .Be(CustomFields.Domain.Enums.FieldSensitivity.None);
    }
}
