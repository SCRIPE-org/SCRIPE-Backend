using System;
using System.Collections.Generic;
using System.Linq;
using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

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
/// independently-verifiable capability. Both are rewritten below as
/// hand-authored expectation tables checked for completeness against the
/// enum FIRST, so a forgotten entry fails by naming the missing member
/// instead of silently computing the wrong default the old exclusion
/// formula would have produced:
/// <see cref="Descriptor_HasOptions_ShouldMatchTheRecordedExpectation_ForEveryEnumMember"/>
/// checks <see cref="ExpectedHasOptions"/>, and
/// <see cref="Descriptor_HasPlaceholder_ShouldMatchTheRecordedExpectation_ForEveryEnumMember"/>
/// checks <see cref="ExpectedHasPlaceholder"/>.
///
/// HasOptions originally (Task 1) compared the presentation Descriptor
/// against <see cref="SelectOptionsOwnership.OwnsOptions"/> -- at the time a
/// genuinely independent persistence-time signal, since <c>OwnsOptions</c>
/// was <c>handler is SelectValueTypeHandler</c>, a concrete-class identity
/// check unrelated to the Descriptor. Wave 3.1 Task 4 (ruling R9.5)
/// correctly replaced that concrete-class check with
/// <c>handler?.Descriptor.HasOptions == true</c> -- the right design, since
/// a future options-owning type now only has to declare
/// <c>HasOptions: true</c> on its own Descriptor to be recognized, with no
/// edit needed in <c>SelectOptionsOwnership</c>. That change, however, made
/// <c>OwnsOptions</c> derive directly FROM the Descriptor it was being
/// compared against, so the Task 1 comparison degenerated into
/// <c>Descriptor.HasOptions == Descriptor.HasOptions</c> -- true by
/// construction, unable to fail for any handler resolved from this file's
/// real DI container. HasOptions is therefore now in exactly the position
/// HasPlaceholder was already in: it has no independent backend signal to
/// check itself against, so <see cref="ExpectedHasOptions"/> is
/// deliberately hand-authored ground truth, same as
/// <see cref="ExpectedHasPlaceholder"/>, and for the same reason.
/// </summary>
public sealed class ValueTypeHandlerDescriptorTests
{
    private static readonly string[] KnownBadgeVariants =
    {
        "default",
        "secondary",
        "info",
        "success",
        "warning",
    };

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
    {
        "text",
        "number",
        "switch",
        "date",
        "select",
        // Wave 3.1 Task 5: LongText's real, honest FieldConfig mapping --
        // generic-form.tsx (SCRIPE-Frontend) already has a "textarea"
        // branch, so this is not a new frontend concept, only the first
        // CustomFields value type to point at it. Deliberately NOT "text":
        // that would silently ship a wrong Descriptor (LongText is not a
        // single-line control) for the sake of avoiding this one-line
        // addition -- see the FieldConfigType-gate failure this type's own
        // Task 5 report records as evidence the gate caught exactly this.
        "textarea",
        // Wave 3.1 Task 7: DateTime's real, honest FieldConfig mapping --
        // generic-form.tsx (SCRIPE-Frontend) already has a "datetime"
        // branch (rendered as an HTML datetime-local input), same
        // "reuse a real frontend concept" precedent LongText's Task 5
        // set for "textarea".
        "datetime",
        // Wave 3.1 Task 8: MultiSelect's real, honest FieldConfig mapping --
        // generic-form.tsx (SCRIPE-Frontend) already has a "multi-select"
        // branch (confirmed by the pre-plan analysis §4.A as needing no
        // core union widening), same "reuse a real frontend concept"
        // precedent as "textarea"/"datetime" above.
        "multi-select",
        // Wave 3.2 Tier B Batch 1: Email/Url/Phone's real, honest
        // FieldConfig mappings -- generic-form.tsx (SCRIPE-Frontend)
        // already has "email"/"url"/"tel" branches (R6), same "reuse a
        // real frontend concept" precedent as every entry above.
        "email",
        "url",
        "tel",
        // Wave 3.2 Tier B Batch 2: Rating's real, honest FieldConfig
        // mapping -- generic-form.tsx (SCRIPE-Frontend) already has a
        // "slider" branch wired to the existing Slider component (R6),
        // same "reuse a real frontend concept" precedent as every entry
        // above. Percent deliberately reuses "number" (already listed
        // above from Number's own entry) rather than adding a new
        // "percent" concept -- see PercentValueTypeHandler's own doc
        // comment for why -- so no new line is needed for it here.
        "slider",
        // Wave 3.3 Backend Task A: Currency also deliberately reuses
        // "number" (already listed above), same reasoning as Percent's
        // own entry immediately above -- see CurrencyValueTypeHandler's
        // own doc comment for why no "currency" FieldConfigType is
        // invented here. No new line needed for it either.
        //
        // Wave 3.3 Backend Task B: Duration also deliberately reuses
        // "number" (already listed above) -- see
        // DurationValueTypeHandler's own doc comment. No new line needed
        // for it either.
        //
        // Time's real, honest FieldConfig mapping -- generic-form.tsx
        // (SCRIPE-Frontend) already declares a "time" member in its
        // FieldConfig["type"] union (R6), even though nothing routes to
        // it correctly yet (GenericForm sends it through DatePicker via
        // an "as any" cast, and DatePicker's own type prop has no "time"
        // branch). See TimeValueTypeHandler's own doc comment for why
        // declaring "time" honestly here is still correct, with the real
        // rendering fix left to this wave's own Frontend batch.
        "time",
        // Color's real, honest FieldConfig mapping -- generic-form.tsx
        // (SCRIPE-Frontend) already declares a "color" member too, also
        // not yet wired to anything beyond a bare native
        // <input type="color">. See ColorValueTypeHandler's own doc
        // comment.
        "color",
        // Wave 4: EntityReference and UserReference SHARE this one entry.
        // "server-select" is already a real member of generic-form.tsx's
        // FieldConfig["type"] union (verified directly against that file)
        // and is already routed there to GenericSelect in searchable mode,
        // so this is the same "reuse a real frontend concept" precedent
        // every entry above follows -- a reference picker IS a select whose
        // options come from the server. No "user-select" member exists in
        // that union, so UserReference deliberately reuses this one rather
        // than declaring a type nothing renders; the two types differ in
        // what the admin catalog calls them and in what they offer, not in
        // the control that draws them.
        "server-select",
        // Wave 3.4: File, Image and RichText each declare a NEW member of
        // generic-form.tsx's FieldConfig["type"] union -- the first entries
        // in this list that are not "reuse a real frontend concept", and
        // deliberately so. That precedent is only right when the existing
        // control produces the RIGHT VALUE SHAPE, and for all three the
        // nearest-looking existing member does not:
        //   "file"     -> <Input type="file">, whose value is a browser
        //                 File object, not a reference to a media row;
        //   "image"    -> an uploader whose value is a base64 string, same;
        //   "richtext" -> a real editor, but drawn by GenericForm's own
        //                 switch reading and writing a BARE STRING, which
        //                 is exactly the shape RichText refuses.
        // Pointing at any of those would render a control whose output the
        // write path 422s -- the "declare a type nothing renders" trap
        // wearing a disguise. Each handler's own Descriptor doc comment
        // records the verification against generic-form.tsx. All three need
        // adding to that union AND to EXTENSION_DRAWN_FIELD_TYPES, or the
        // core form draws them itself and emits the wrong shape.
        "media-file",
        "media-image",
        "rich-text",
    };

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
            // Wave 3.1 Task 5: LongText is a free-text control same as Text --
            // it needs a placeholder just as much as Text does.
            [CustomFieldValueType.LongText] = true,
            // Wave 3.1 Task 7 (ruling R7): DateTime has no placeholder --
            // exactly the case the old identity-based
            // `Type is not (Boolean or Date)` formula got wrong (DateTime is
            // neither Boolean nor Date, so that formula would have computed
            // true here). This is the concrete failure this file's Task 1
            // rewrite exists to catch.
            [CustomFieldValueType.DateTime] = false,
            // Wave 3.1 Task 8: MultiSelect has a placeholder concept -- the same
            // GenericSelect component it renders through already shows one in
            // multi mode (generic-select.tsx's isMultiSelect ternary).
            [CustomFieldValueType.MultiSelect] = true,
            // Wave 3.2 Tier B Batch 1: Email/Url/Phone are all plain single-line
            // text inputs (email/url/tel HTML input types) -- same placeholder
            // concept as Text/Number/Select.
            [CustomFieldValueType.Email] = true,
            [CustomFieldValueType.Url] = true,
            [CustomFieldValueType.Phone] = true,
            // Wave 3.2 Tier B Batch 2: Percent renders through the same
            // "number" input Number already does, so it has the same
            // placeholder concept. Rating does NOT -- verified directly
            // against generic-form.tsx's "slider"/"range" branch: it passes
            // the Slider component value/min/max/step with no placeholder
            // prop anywhere, and core/ui/slider.tsx (a Radix drag control)
            // has no placeholder concept at all. This is the same case
            // DateTime's own entry above exists to catch: the old identity
            // formula (`Type is not Boolean/Date`) would have wrongly
            // computed true here too.
            [CustomFieldValueType.Percent] = true,
            [CustomFieldValueType.Rating] = false,
            // Wave 3.3 Backend Task A: Currency's amount renders through the
            // same "number" input Number/Percent already do, so it has the
            // same placeholder concept.
            [CustomFieldValueType.Currency] = true,
            // Wave 3.3 Backend Task B: Duration renders through the same
            // "number" input too, so it has a placeholder. Time and Color do
            // NOT -- matching Date/DateTime's own precedent (native temporal
            // controls have no placeholder concept in this codebase's
            // convention) and Rating's own precedent (a picker-style control
            // that never had a text-entry placeholder to begin with). See
            // each handler's own doc comment.
            [CustomFieldValueType.Duration] = true,
            [CustomFieldValueType.Time] = false,
            [CustomFieldValueType.Color] = false,
            // Wave 4: both reference types render through a SEARCH box
            // (generic-form.tsx routes "server-select" to GenericSelect in
            // searchable mode), and a search box has a placeholder -- the same
            // reasoning MultiSelect's own entry above gives for its own
            // GenericSelect-backed control, not Date/Time/Color's "a native
            // picker has no text entry" reasoning.
            [CustomFieldValueType.EntityReference] = true,
            [CustomFieldValueType.UserReference] = true,
            // Wave 3.4: FALSE for both media types, and this is the ONE place
            // their Descriptors depart from the reference family they inherit
            // from -- a deliberate entry, not a copy of the two lines above.
            // EntityReference/UserReference declare true because their control
            // genuinely IS a search box. A media reference has no free text to
            // prompt for: whichever shape its control settles into -- a picker
            // over the record's own media, or an uploader that creates the file
            // with the owner pair already set -- nothing in it is a text input
            // a placeholder could fill, so true would put a field in the admin
            // catalog that nothing consumes. Same case DateTime's and Rating's
            // entries above exist to catch.
            [CustomFieldValueType.File] = false,
            [CustomFieldValueType.Image] = false,
            // RichText DOES have one, following LongText's own entry: an editor
            // prompts an empty field the same way a textarea does.
            [CustomFieldValueType.RichText] = true,
        };

    /// <summary>
    /// Ground truth for HasOptions, per value type. Wave 3.1 Task 4 (ruling
    /// R9.5) rewrote <see cref="SelectOptionsOwnership.OwnsOptions"/> to
    /// derive directly from <c>handler.Descriptor.HasOptions</c> --
    /// <c>registry.TryGet(type, out var handler) &amp;&amp;
    /// handler?.Descriptor.HasOptions == true</c> -- instead of the
    /// concrete-class identity check (<c>handler is
    /// SelectValueTypeHandler</c>) it replaced. That was the correct design
    /// change (a future options-owning type only has to declare
    /// <c>HasOptions: true</c> on its own Descriptor, recognized here
    /// automatically), but it means HasOptions no longer has an independent
    /// backend signal to compare itself against: OwnsOptions IS
    /// Descriptor.HasOptions now, by construction, for any handler resolved
    /// from the same container. HasOptions is therefore in exactly the
    /// position <see cref="ExpectedHasPlaceholder"/> is already in --
    /// hand-authored ground truth, checked for completeness against the enum
    /// FIRST so a forgotten entry fails by naming the missing member, not by
    /// silently comparing a value to itself.
    /// </summary>
    private static readonly IReadOnlyDictionary<CustomFieldValueType, bool> ExpectedHasOptions =
        new Dictionary<CustomFieldValueType, bool>
        {
            [CustomFieldValueType.Text] = false,
            [CustomFieldValueType.Number] = false,
            [CustomFieldValueType.Boolean] = false,
            [CustomFieldValueType.Date] = false,
            [CustomFieldValueType.Select] = true,
            // Wave 3.1 Task 5: LongText never owns an Options list -- same as Text.
            [CustomFieldValueType.LongText] = false,
            // Wave 3.1 Task 7: DateTime never owns an Options list either.
            [CustomFieldValueType.DateTime] = false,
            // Wave 3.1 Task 8: MultiSelect DOES own an Options list -- the same
            // CustomField.Options string Select's own definition-authoring uses
            // (PD-3/R1: only the STORED value's cardinality differs between the
            // two types, not how their option list is authored). This is the
            // concrete case Task 4's capability-driven OwnsOptions rewrite
            // (handler.Descriptor.HasOptions, replacing the old
            // `handler is SelectValueTypeHandler` concrete-class test) exists to
            // get right with no further edit to SelectOptionsOwnership.cs -- see
            // this task's own report for confirmation.
            [CustomFieldValueType.MultiSelect] = true,
            // Wave 3.2 Tier B Batch 1: none of Email/Url/Phone owns an Options
            // list -- all three are free-form (structurally validated) scalar
            // input, same as Text/LongText.
            [CustomFieldValueType.Email] = false,
            [CustomFieldValueType.Url] = false,
            [CustomFieldValueType.Phone] = false,
            // Wave 3.2 Tier B Batch 2: Percent and Rating are both bounded
            // numeric scalars, not options lists -- same as Number.
            [CustomFieldValueType.Percent] = false,
            [CustomFieldValueType.Rating] = false,
            // Wave 3.3 Backend Task A: Currency is a two-piece scalar
            // (amount + currency code), not an options list -- same as
            // DateTime's own two-piece value.
            [CustomFieldValueType.Currency] = false,
            // Wave 3.3 Backend Task B: Duration, Time and Color are all
            // plain single-column scalars, none of them owns an options
            // list -- same as Number/Text/LongText.
            [CustomFieldValueType.Duration] = false,
            [CustomFieldValueType.Time] = false,
            [CustomFieldValueType.Color] = false,
            // Wave 4: FALSE for both, and load-bearing rather than incidental.
            // A reference type genuinely does want a piece of definition-level
            // configuration one day (WHICH entity type may this field point
            // at), and CustomField.Options is the only definition-level
            // free-text slot available -- so declaring true here is a real
            // temptation, not a hypothetical one. It would be wrong: HasOptions
            // is what SelectOptionsOwnership reads to decide a type is
            // Select-SHAPED, which would then REQUIRE an Options string at
            // definition time and route the stored value through Select's own
            // FieldOption id resolution and the read side's option rendering. A
            // target-type constraint is not an option list and must not be
            // modelled as one. See EntityReferenceValueTypeHandler's own doc
            // comment for what carries the target instead this wave.
            [CustomFieldValueType.EntityReference] = false,
            [CustomFieldValueType.UserReference] = false,
            // Wave 3.4: false for all three, for the reason the two reference
            // entries above give -- HasOptions is what SelectOptionsOwnership
            // reads to decide a type is Select-SHAPED, so true would REQUIRE a
            // definition-level Options string and route the stored value
            // through Select's own FieldOption id resolution. File and Image
            // carry a code-owned target allowlist plus an optional definition
            // pin, neither of which is an option list; RichText carries prose.
            // Ruling R8.4 kept LongText out of the options and validator
            // families, and RichText stays out of both for the same reason.
            [CustomFieldValueType.File] = false,
            [CustomFieldValueType.Image] = false,
            [CustomFieldValueType.RichText] = false,
        };

    /// <summary>
    /// Wave 4 follow-up: which value types declare the
    /// <see cref="IEntityTargetedValueTypeHandler"/> capability -- i.e. which may legally carry a
    /// per-definition target entity type (<c>CustomField.ReferenceTargetEntityTypeKey</c>).
    ///
    /// <para>
    /// Hand-authored ground truth, for the same reason <see cref="ExpectedHasOptions"/> is: the signal
    /// this table checks (<c>ReferenceTargetOwnership.OwnsTargetEntityType</c>) derives its answer from
    /// the handler declaring the interface, so comparing it to anything else derived the same way would
    /// be true by construction. The value of the table is that adding a value type -- or, worse, adding
    /// the interface to an existing handler -- has to be stated here deliberately.
    /// </para>
    ///
    /// <para>
    /// A false here is a real claim, not a default. It says the value path will never read a target key
    /// for this type, so the definition gate must REFUSE one rather than store configuration nothing
    /// enforces. Flipping one to true without giving that type's handler a real allowlist and a real
    /// Validate check would be the silent version of that failure.
    /// </para>
    /// </summary>
    private static readonly IReadOnlyDictionary<
        CustomFieldValueType,
        bool
    > ExpectedOwnsTargetEntityType = new Dictionary<CustomFieldValueType, bool>
    {
        [CustomFieldValueType.Text] = false,
        [CustomFieldValueType.Number] = false,
        [CustomFieldValueType.Boolean] = false,
        [CustomFieldValueType.Date] = false,
        [CustomFieldValueType.Select] = false,
        [CustomFieldValueType.LongText] = false,
        [CustomFieldValueType.DateTime] = false,
        [CustomFieldValueType.MultiSelect] = false,
        [CustomFieldValueType.Email] = false,
        [CustomFieldValueType.Url] = false,
        [CustomFieldValueType.Phone] = false,
        [CustomFieldValueType.Percent] = false,
        [CustomFieldValueType.Rating] = false,
        [CustomFieldValueType.Currency] = false,
        [CustomFieldValueType.Duration] = false,
        [CustomFieldValueType.Time] = false,
        [CustomFieldValueType.Color] = false,
        // The types that point at a record in another entity type, and therefore the only ones a
        // definition may pin. UserReference inherits the capability from EntityReference rather
        // than re-declaring it -- see its own doc comment.
        [CustomFieldValueType.EntityReference] = true,
        [CustomFieldValueType.UserReference] = true,
        // Wave 3.4: TRUE for both media types, and INHERITED rather than chosen -- File and Image
        // extend EntityReferenceValueTypeHandler, so they pick up IEntityTargetedValueTypeHandler
        // whether or not anyone thought about it. That is exactly the "adding the interface to an
        // existing handler" case this table's own doc comment warns about, so it is recorded here
        // deliberately: an admin CAN pin a File field's target, and that is only harmless because
        // NormalizeTargetEntityTypeKey runs the same single-key media.file allowlist Validate runs
        // at value time. ReferenceTargetPinTests proves both halves. Flipping either of these to
        // false would make the definition gate refuse the one key these types accept.
        [CustomFieldValueType.File] = true,
        [CustomFieldValueType.Image] = true,
        // RichText points at nothing -- neither IEntityTargetedValueTypeHandler nor
        // IReferenceValidatingValueTypeHandler. A target key on it would be configuration nothing
        // on the value path ever reads.
        [CustomFieldValueType.RichText] = false,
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
    private static (
        IReadOnlyList<IValueTypeHandler> Handlers,
        IValueTypeHandlerRegistry Registry
    ) ResolveFromRealContainer()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Substitute.For<ILocalizer>());
        services.AddSingleton<ILogger<TextValueTypeHandler>>(
            NullLogger<TextValueTypeHandler>.Instance
        );
        // Wave 4: three more dependencies AddCustomFieldsApplication does not itself register, added
        // for the same reason ILocalizer and ILogger<T> above are -- they belong to Core's own
        // registration, and a real caller of this extension method has them already.
        // EntityReferenceValueTypeHandler and UserReferenceValueTypeHandler are the first handlers to
        // need anything beyond ILocalizer, so this is also the first time this method has had to grow
        // for a handler's dependencies rather than only for its registration line. Substitutes, not
        // fakes with behaviour: nothing in THIS file exercises a handler's logic, only its Descriptor
        // and its presence in the container.
        services.AddSingleton(Substitute.For<IEntityTypeRegistry>());
        services.AddSingleton(Substitute.For<IIdEncryptionService>());
        services.AddSingleton(Substitute.For<IEntityReadAuthorizer>());
        // Wave 3.4: a fourth dependency AddCustomFieldsApplication does not register -- but NOT for the
        // same reason as the three above. Those three belong to Core's own registration, so any host
        // that got as far as calling this extension method has them. IMediaFileOwnershipReader belongs
        // to a sibling BUSINESS module: its only registration in the whole solution is AddMediaModule
        // (Media.Infrastructure/DependencyInjection.cs), so a caller of AddCustomFieldsApplication has
        // it only when the Media module is loaded in the same process. This substitute therefore stands
        // in for the Media module, not for a registration a real caller is guaranteed to have.
        // FileValueTypeHandler and ImageValueTypeHandler are the only handlers that take it; without
        // this line GetServices<IValueTypeHandler>() below throws while activating FileValueTypeHandler,
        // so every test in this file fails at the shared container build rather than as one clean
        // completeness-gate assertion.
        //
        // That is NOT the failure a Media-less production deployment would hit. Nothing under
        // src/Host/API configures ValidateOnBuild/ValidateScopes, so such a deployment starts up fine
        // and then 500s on the FIRST custom-field request -- and takes all 22 value types down with it,
        // not just the two media ones, because ValueTypeHandlerRegistry is constructed from
        // IEnumerable<IValueTypeHandler> and so cannot be built at all. What fails that deployment loud
        // at startup instead is the CustomFields/Media composition guard in
        // ModuleRegistration.RegisterModules (src/Host/API/Extensions/ModuleRegistration.cs); this test
        // deliberately does not double as that guard, which is why the substitute is safe here.
        services.AddSingleton(Substitute.For<IMediaFileOwnershipReader>());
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
    private static readonly Lazy<(
        IReadOnlyList<IValueTypeHandler> Handlers,
        IValueTypeHandlerRegistry Registry
    )> RealContainer = new(ResolveFromRealContainer);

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
    public void Descriptor_ShouldHaveExactlyOneRegisteredHandler_PerEnumMember(
        CustomFieldValueType type
    )
    {
        AllHandlers()
            .Should()
            .ContainSingle(
                h => h.Type == type,
                $"CustomFieldValueType.{type} must have exactly one IValueTypeHandler registered in "
                    + "AddCustomFieldsApplication (CustomFields.Application/DependencyInjection.cs) and resolvable "
                    + "through the real DI container -- a missing registration line, a handler nobody wrote, or a "
                    + "duplicate registration would all be silently invisible without this check"
            );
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
    /// CAPABILITY-driven (R10): completeness against the enum is checked
    /// FIRST and independently (see <see cref="ExpectedHasOptions"/>'s own
    /// doc comment), so a type with no recorded expectation fails by naming
    /// the missing member. This replaces a prior version of this test that
    /// compared <c>handler.Descriptor.HasOptions</c> against
    /// <c>SelectOptionsOwnership.OwnsOptions</c> -- since Wave 3.1 Task 4,
    /// <c>OwnsOptions</c> derives directly from
    /// <c>handler.Descriptor.HasOptions</c> (see that method's own doc
    /// comment), so that comparison had degenerated into
    /// <c>Descriptor.HasOptions == Descriptor.HasOptions</c> and could not
    /// fail for any handler resolved from this file's real DI container.
    /// This table is the real check now: it fails for any handler whose
    /// HasOptions doesn't match the deliberately-recorded expectation for
    /// its type.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllValueTypes))]
    public void Descriptor_HasOptions_ShouldMatchTheRecordedExpectation_ForEveryEnumMember(
        CustomFieldValueType type
    )
    {
        ExpectedHasOptions
            .Should()
            .ContainKey(
                type,
                $"CustomFieldValueType.{type} has no recorded HasOptions expectation in this test's "
                    + "ExpectedHasOptions table -- add one (see that field's own doc comment) before this type "
                    + "can ship"
            );

        var handler = AllHandlers().SingleOrDefault(h => h.Type == type);
        handler
            .Should()
            .NotBeNull(
                $"CustomFieldValueType.{type} must have a registered handler (see "
                    + $"{nameof(Descriptor_ShouldHaveExactlyOneRegisteredHandler_PerEnumMember)}) before its "
                    + "HasOptions can be checked"
            );

        handler!
            .Descriptor.HasOptions.Should()
            .Be(
                ExpectedHasOptions[type],
                $"{type}'s ValueTypeDescriptor.HasOptions must match this test's recorded expectation"
            );
    }

    /// <summary>
    /// Wave 4 follow-up: the same completeness-then-value shape as the two Descriptor tables above,
    /// applied to the target-entity-type capability. Completeness is checked FIRST and independently, so
    /// a new value type fails by NAMING itself rather than by silently inheriting whichever default an
    /// exclusion formula would have computed -- the correction ruling R10 made after two identity-driven
    /// invariants in this file would have failed outright the moment Wave 3.1 shipped.
    ///
    /// <para>
    /// Read through <c>ReferenceTargetOwnership.OwnsTargetEntityType</c> against the REAL container's
    /// registry, not by testing the handler instance for the interface directly: the helper is what
    /// every call site actually uses, and routing through it also covers the registry lookup that a
    /// missing DI registration would break.
    /// </para>
    /// </summary>
    [Theory]
    [MemberData(nameof(AllValueTypes))]
    public void OwnsTargetEntityType_ShouldMatchTheRecordedExpectation_ForEveryEnumMember(
        CustomFieldValueType type
    )
    {
        ExpectedOwnsTargetEntityType
            .Should()
            .ContainKey(
                type,
                $"CustomFieldValueType.{type} has no recorded target-entity-type expectation in this "
                    + "test's ExpectedOwnsTargetEntityType table -- add one (see that field's own doc comment) "
                    + "before this type can ship"
            );

        Registry
            .OwnsTargetEntityType(type)
            .Should()
            .Be(
                ExpectedOwnsTargetEntityType[type],
                $"{type}'s IEntityTargetedValueTypeHandler capability must match this test's recorded "
                    + "expectation"
            );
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
        CustomFieldValueType type
    )
    {
        ExpectedHasPlaceholder
            .Should()
            .ContainKey(
                type,
                $"CustomFieldValueType.{type} has no recorded HasPlaceholder expectation in this test's "
                    + "ExpectedHasPlaceholder table -- add one (see that field's own doc comment) before this type "
                    + "can ship"
            );

        var handler = AllHandlers().SingleOrDefault(h => h.Type == type);
        handler
            .Should()
            .NotBeNull(
                $"CustomFieldValueType.{type} must have a registered handler (see "
                    + $"{nameof(Descriptor_ShouldHaveExactlyOneRegisteredHandler_PerEnumMember)}) before its "
                    + "HasPlaceholder can be checked"
            );

        handler!
            .Descriptor.HasPlaceholder.Should()
            .Be(
                ExpectedHasPlaceholder[type],
                $"{type}'s ValueTypeDescriptor.HasPlaceholder must match this test's recorded expectation"
            );
    }
}
