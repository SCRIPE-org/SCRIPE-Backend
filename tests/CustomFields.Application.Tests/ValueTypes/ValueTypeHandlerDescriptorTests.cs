using System;
using System.Collections.Generic;
using System.Linq;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Tests.ValueTypes;

/// <summary>
/// Enum-driven backend completeness gate for the value-type system (Wave 3.1
/// Task 1, ruling R10). Landed FIRST, before any of Wave 3.1's four new
/// types, because this is exactly the moment a silent partial registration
/// is most likely.
///
/// Before this task, <c>AllHandlers()</c> returned a hand-maintained literal
/// 5-instance list, and <c>Descriptor_ShouldCoverAllFiveKnownValueTypes_ExactlyOnce</c>
/// asserted against THAT list, not against <c>CustomFieldValueType</c> itself
/// -- grep confirmed no <c>Enum.GetValues</c> anywhere in this module or its
/// tests. Adding an enum member and forgetting its handler, its
/// <c>AddCustomFieldsApplication</c> DI line (CustomFields.Application/
/// DependencyInjection.cs), or its Descriptor failed ZERO unit tests; the
/// only backstop was a runtime 422 from two TryGet call sites.
///
/// <c>AllHandlers()</c> now resolves from the REAL DI container --
/// <c>AddCustomFieldsApplication()</c> itself, the exact extension method
/// production startup calls -- instead of a hand-written instantiation
/// list. A missing DI registration line is now invisible to THIS class the
/// same way it would be at real app startup: <see cref="ResolveFromRealContainer"/>
/// simply won't return that handler, and every test below that iterates
/// <c>AllHandlers()</c> (label keys, badge variants, field-config types)
/// automatically "folds in" any newly-registered handler without further
/// edits to those tests -- see <see cref="KnownFieldConfigTypes"/>'s own
/// doc comment. <see cref="Descriptor_ShouldHaveExactlyOneRegisteredHandler_PerEnumMember"/>
/// is the completeness gate itself: a <c>[Theory]</c> over
/// <c>Enum.GetValues&lt;CustomFieldValueType&gt;()</c>, so a future member
/// is picked up automatically, and its failure message names the specific
/// missing member rather than reporting a generic count mismatch.
///
/// This file previously carried two IDENTITY-driven invariants --
/// <c>HasOptions == (Type == Select)</c> and <c>HasPlaceholder == (Type is
/// not Boolean/Date)</c> -- that would have failed OUTRIGHT the moment Wave
/// 3.1 shipped DateTime (<c>HasPlaceholder: false</c>, not Boolean/Date) or
/// MultiSelect (<c>HasOptions: true</c>, not Select), because both formulas
/// hardcode an exhaustive exception list by enum identity rather than by any
/// independently-verifiable capability. Both are rewritten below:
/// <see cref="Descriptor_HasOptions_ShouldAgreeWith_SelectOptionsOwnership_ForEveryHandler"/>
/// ties the presentation Descriptor to <see cref="SelectOptionsOwnership.OwnsOptions"/>
/// -- the REAL persistence-time enforcement rule, a genuinely independent
/// production capability signal, not a hardcoded type name in this test
/// (exactly what <see cref="ValueTypeDescriptor"/>'s own doc comment on
/// <c>HasOptions</c> already calls for: "Both must agree per type ...
/// neither is implemented in terms of the other"). HasPlaceholder has no
/// equivalent independent backend signal anywhere in this module (it is
/// pure UI-presentation data -- the only other mirror of it,
/// NO_PLACEHOLDER_VALUE_TYPES, lives in the frontend registry, unreachable
/// from here), so <see cref="ExpectedHasPlaceholder"/> stays hand-authored
/// ground truth -- but is now checked for completeness against the enum
/// FIRST, so a forgotten entry fails by naming the missing member instead of
/// silently computing the wrong default the old exclusion formula would
/// have produced.
/// </summary>
public sealed class ValueTypeHandlerDescriptorTests
{
    private static readonly string[] KnownBadgeVariants =
        { "default", "secondary", "info", "success", "warning" };

    /// <summary>
    /// Allowlist of legal <c>FieldConfigType</c> strings (mirrors the
    /// frontend's <c>FieldConfig["type"]</c> union). Still hand-maintained --
    /// a brand-new FieldConfigType value is a real, deliberate product
    /// decision that deserves an explicit line here, same as
    /// <see cref="KnownBadgeVariants"/>. What changed in this task is not
    /// this list's content but what feeds it: since <c>AllHandlers()</c> now
    /// resolves every DI-registered handler rather than a hand-picked 5,
    /// <see cref="Descriptor_FieldConfigType_ShouldBeANonBlankKnownType_ForEveryHandler"/>
    /// automatically covers any newly-registered handler and fails loudly if
    /// its FieldConfigType isn't listed here yet -- previously, a handler
    /// left out of the old literal <c>AllHandlers()</c> list was invisible
    /// to this check entirely.
    /// </summary>
    private static readonly string[] KnownFieldConfigTypes =
        { "text", "number", "switch", "date", "select" };

    /// <summary>
    /// Ground truth for HasPlaceholder, per value type. Unlike HasOptions
    /// (which <see cref="SelectOptionsOwnership.OwnsOptions"/> independently
    /// computes from real persistence-time enforcement logic), the backend
    /// has no other concept anywhere of "does this type accept a
    /// placeholder" -- <c>PlaceholderEn</c>/<c>PlaceholderAr</c> on
    /// <c>CustomField</c>/<c>FieldVersion</c> are user-authored display
    /// text, not a per-type capability flag, and the only other mirror of
    /// this exact fact (<c>NO_PLACEHOLDER_VALUE_TYPES</c>) lives in the
    /// frontend registry, unreachable from a backend test. This table is
    /// therefore necessarily hand-authored UI-capability data, same as the
    /// invariant it replaces.
    ///
    /// What changes is HOW a missing entry fails.
    /// <c>Type is not (Boolean or Date)</c> computed <c>true</c> BY DEFAULT
    /// for any type not named in that formula, so a newly-added type with a
    /// genuinely-false HasPlaceholder failed with a plain boolean mismatch
    /// that never told anyone this table needed a new line.
    /// <see cref="Descriptor_HasPlaceholder_ShouldMatchTheRecordedExpectation_ForEveryEnumMember"/>
    /// checks completeness against <c>Enum.GetValues&lt;CustomFieldValueType&gt;()</c>
    /// FIRST and independently of the value comparison, so a forgotten entry
    /// fails by NAMING the missing member, not by silently defaulting.
    /// </summary>
    private static readonly IReadOnlyDictionary<CustomFieldValueType, bool> ExpectedHasPlaceholder =
        new Dictionary<CustomFieldValueType, bool>
        {
            [CustomFieldValueType.Text] = true,
            [CustomFieldValueType.Number] = true,
            [CustomFieldValueType.Boolean] = false,
            [CustomFieldValueType.Date] = false,
            [CustomFieldValueType.Select] = true,
        };

    /// <summary>
    /// Builds a real, minimal DI container using the ACTUAL
    /// <c>AddCustomFieldsApplication()</c> extension method (CustomFields.
    /// Application/DependencyInjection.cs) -- not a hand-written
    /// instantiation list -- and resolves both the handler set and the
    /// registry from it. <c>ILocalizer</c> and <c>ILogger&lt;TextValueTypeHandler&gt;</c>
    /// are the only two dependencies <c>AddCustomFieldsApplication</c> does
    /// NOT itself register (that's normally done by
    /// <c>LocalizationServiceCollectionExtensions</c> and the generic host,
    /// respectively -- see that file's own DI comment), so they're supplied
    /// here exactly as any real caller of this extension method would need
    /// to. Everything else -- every <c>IValueTypeHandler</c> registration
    /// and the registry itself -- comes from the real registration code, so
    /// a missing/mistyped line there is invisible here exactly as it would
    /// be at real app startup.
    /// </summary>
    private static (IReadOnlyList<IValueTypeHandler> Handlers, IValueTypeHandlerRegistry Registry)
        ResolveFromRealContainer()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Substitute.For<ILocalizer>());
        services.AddSingleton<ILogger<TextValueTypeHandler>>(NullLogger<TextValueTypeHandler>.Instance);
        services.AddCustomFieldsApplication();

        var provider = services.BuildServiceProvider();
        var handlers = provider.GetServices<IValueTypeHandler>().ToList();
        var registry = provider.GetRequiredService<IValueTypeHandlerRegistry>();

        return (handlers, registry);
    }

    /// <summary>
    /// Built once per test run (not per test method) -- a fresh
    /// ServiceProvider per assertion buys nothing here since nothing
    /// mutates it, and rebuilding it ~15 times across this file's tests
    /// would just be wasted container-build cost.
    /// </summary>
    private static readonly Lazy<(IReadOnlyList<IValueTypeHandler> Handlers, IValueTypeHandlerRegistry Registry)>
        RealContainer = new(ResolveFromRealContainer);

    private static IReadOnlyList<IValueTypeHandler> AllHandlers() => RealContainer.Value.Handlers;

    private static IValueTypeHandlerRegistry Registry => RealContainer.Value.Registry;

    public static IEnumerable<object[]> AllValueTypes() =>
        Enum.GetValues<CustomFieldValueType>().Select(type => new object[] { type });

    /// <summary>
    /// THE COMPLETENESS GATE. A <c>[Theory]</c> over the real enum -- not
    /// over <c>AllHandlers()</c> -- so a brand-new <c>CustomFieldValueType</c>
    /// member is picked up automatically the moment it's added, with no
    /// edit to this file required. Asserts against <c>AllHandlers()</c>
    /// (the REAL DI-resolved set), so this fails for all three ways a type
    /// can be silently incomplete: no handler class written at all, a
    /// handler class written but never added to
    /// <c>AddCustomFieldsApplication</c>'s registration lines, or two
    /// handlers accidentally registered for the same <c>Type</c> (caught by
    /// ContainSingle's own multiplicity check, not just presence).
    /// </summary>
    [Theory]
    [MemberData(nameof(AllValueTypes))]
    public void Descriptor_ShouldHaveExactlyOneRegisteredHandler_PerEnumMember(CustomFieldValueType type)
    {
        AllHandlers().Should().ContainSingle(
            h => h.Type == type,
            $"CustomFieldValueType.{type} must have exactly one IValueTypeHandler registered in " +
            "AddCustomFieldsApplication (CustomFields.Application/DependencyInjection.cs) and resolvable " +
            "through the real DI container -- a missing registration line, a handler nobody wrote, or a " +
            "duplicate registration would all be silently invisible without this check");
    }

    [Fact]
    public void Descriptor_ShouldBeNonNull_ForEveryHandler()
    {
        foreach (var handler in AllHandlers())
        {
            handler.Descriptor.Should().NotBeNull();
        }
    }

    [Fact]
    public void Descriptor_LabelKey_ShouldBeNonBlank_AndUnderTheValueTypesNamespace_ForEveryHandler()
    {
        foreach (var handler in AllHandlers())
        {
            handler.Descriptor.LabelKey.Should().NotBeNullOrWhiteSpace();
            handler.Descriptor.LabelKey.Should().StartWith("customField.valueTypes.");
        }
    }

    [Fact]
    public void Descriptor_LabelKeys_ShouldBeUnique_AcrossAllHandlers()
    {
        var labelKeys = AllHandlers().Select(h => h.Descriptor.LabelKey).ToList();

        labelKeys.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Descriptor_BadgeVariant_ShouldBeANonBlankKnownVariant_ForEveryHandler()
    {
        foreach (var handler in AllHandlers())
        {
            handler.Descriptor.BadgeVariant.Should().NotBeNullOrWhiteSpace();
            handler.Descriptor.BadgeVariant.Should().BeOneOf(KnownBadgeVariants);
        }
    }

    [Fact]
    public void Descriptor_FieldConfigType_ShouldBeANonBlankKnownType_ForEveryHandler()
    {
        foreach (var handler in AllHandlers())
        {
            handler.Descriptor.FieldConfigType.Should().NotBeNullOrWhiteSpace();
            handler.Descriptor.FieldConfigType.Should().BeOneOf(KnownFieldConfigTypes);
        }
    }

    /// <summary>
    /// CAPABILITY-driven (R10), not identity-driven: ties the presentation
    /// Descriptor's HasOptions to <see cref="SelectOptionsOwnership.OwnsOptions"/>
    /// -- the real rule <c>ValidateOptionsOwnership</c> enforces at
    /// definition-creation time -- resolved from the SAME real DI container
    /// as <c>AllHandlers()</c>, instead of a hardcoded
    /// <c>handler.Type == CustomFieldValueType.Select</c> comparison. The two
    /// are deliberately maintained as separate implementations (see
    /// ValueTypeDescriptor.HasOptions's own doc comment: "Both must agree
    /// per type ... neither is implemented in terms of the other"), so
    /// nothing else in the codebase would catch them silently disagreeing --
    /// this is that check. Not vacuous: it fails for any handler whose
    /// Descriptor claims an options-ownership capability the real
    /// enforcement rule doesn't grant, or vice versa, regardless of which
    /// CustomFieldValueType is involved.
    /// </summary>
    [Fact]
    public void Descriptor_HasOptions_ShouldAgreeWith_SelectOptionsOwnership_ForEveryHandler()
    {
        foreach (var handler in AllHandlers())
        {
            var ownsOptions = Registry.OwnsOptions(handler.Type);

            handler.Descriptor.HasOptions.Should().Be(
                ownsOptions,
                $"{handler.Type}'s ValueTypeDescriptor.HasOptions must agree with " +
                "SelectOptionsOwnership.OwnsOptions for the same type -- they are deliberately separate " +
                "implementations of the same options-ownership fact, so a disagreement here is a real bug " +
                "nothing else would catch");
        }
    }

    /// <summary>
    /// CAPABILITY-driven (R10): completeness against the enum is checked
    /// FIRST and independently (see <see cref="ExpectedHasPlaceholder"/>'s
    /// own doc comment), so a type with no recorded expectation fails by
    /// naming the missing member rather than by silently defaulting to
    /// whatever an inline <c>Type is not (Boolean or Date)</c>-style formula
    /// would have computed for it.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllValueTypes))]
    public void Descriptor_HasPlaceholder_ShouldMatchTheRecordedExpectation_ForEveryEnumMember(
        CustomFieldValueType type)
    {
        ExpectedHasPlaceholder.Should().ContainKey(
            type,
            $"CustomFieldValueType.{type} has no recorded HasPlaceholder expectation in this test's " +
            "ExpectedHasPlaceholder table -- add one (see that field's own doc comment) before this type " +
            "can ship");

        var handler = AllHandlers().SingleOrDefault(h => h.Type == type);
        handler.Should().NotBeNull(
            $"CustomFieldValueType.{type} must have a registered handler (see " +
            $"{nameof(Descriptor_ShouldHaveExactlyOneRegisteredHandler_PerEnumMember)}) before its " +
            "HasPlaceholder can be checked");

        handler!.Descriptor.HasPlaceholder.Should().Be(
            ExpectedHasPlaceholder[type],
            $"{type}'s ValueTypeDescriptor.HasPlaceholder must match this test's recorded expectation");
    }
}
