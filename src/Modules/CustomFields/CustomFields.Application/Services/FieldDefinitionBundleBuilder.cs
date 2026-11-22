using CustomFields.Application.Helpers;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Services;

/// <summary>
/// The one place that knows how to build a FieldDefinition + FieldVersion
/// (+ FieldOptions for Select) from a CustomField -- extracted from Wave 1
/// Step 1.2's BackfillFieldDefinitionsCommandHandler (which had this logic
/// inline) so Step 1.3's CreateCustomFieldCommandHandler can mint the same
/// shape for brand-new fields (design spec analysis doc, ruling D13)
/// without duplicating the field mapping in two places. Pure construction
/// only -- no repository access, no SaveChangesAsync, no side effects. The
/// caller is responsible for adding the returned entities to its own
/// tracked context and committing.
/// </summary>
public interface IFieldDefinitionBundleBuilder
{
    FieldDefinitionBundle Build(CustomField source);
}

/// <summary>
/// One FieldDefinition, its FieldVersion, and (Select only) its FieldOptions
/// -- always created together, always in this dependency order.
/// </summary>
public sealed record FieldDefinitionBundle(
    FieldDefinition Definition,
    FieldVersion Version,
    IReadOnlyList<FieldOption> Options
);

/// <summary>
/// Represents the FieldDefinitionBundleBuilder type.
/// </summary>
public sealed class FieldDefinitionBundleBuilder : IFieldDefinitionBundleBuilder
{
    private readonly IValueTypeHandlerRegistry _registry;

    // Wave 2 Step 2.1 Task 9: registry-driven Options-ownership check
    // (SelectOptionsOwnership.OwnsOptions) replaces the hardcoded
    // `source.ValueType == CustomFieldValueType.Select` this class used to
    // gate BuildOptions with. IValueTypeHandlerRegistry is AddScoped (Task 7
    // fixed a captive-dependency bug: it depends on AddScoped ILocalizer
    // through its handlers), so this class's own DI registration moved from
    // AddSingleton to AddScoped alongside this change
    // (CustomFields.Infrastructure/DependencyInjection.cs) -- both its
    // callers (CreateCustomFieldCommandHandler, BackfillFieldDefinitionsCommandHandler)
    // are themselves Scoped AstraFlow.Mediator request handlers, so this is
    // safe (never captured by anything longer-lived).
    public FieldDefinitionBundleBuilder(IValueTypeHandlerRegistry registry)
    {
        _registry = registry;
    }

    public FieldDefinitionBundle Build(CustomField source)
    {
        // D2 (Step 1.2): reuse the source Guid verbatim -- zero new columns,
        // free idempotency key, no NULL-trap (unlike TenantId, Id is never
        // null). D13 extends this convention to every NEW CustomField too.
        var definition = new FieldDefinition
        {
            Id = source.Id,
            TenantId = source.TenantId,
            EntityTypeKey = source.EntityTypeKey,
            StableKey = source.Key,
            LabelEn = source.LabelEn,
            LabelAr = source.LabelAr,
            IsRequired = source.IsRequired,
            IsActive = source.IsActive,
            // Wave 6 ruling R10: copied from the source, not hardcoded. These two were landing
            // columns pinned to false/None with nothing able to set them, which meant an exporter
            // honouring IsExportable would export ZERO columns. IsSearchable stays hardcoded
            // deliberately -- see this method's own note below.
            IsExportable = source.IsExportable,
            Sensitivity = source.Sensitivity,
            // Still hardcoded, and deliberately so: nothing reads IsSearchable. Its only consumer
            // would be row 6.1's projection, which is blocked on the cross-module query contract.
            // Adding a write path for a flag no code reads would create exactly the inert column
            // ruling R10 catalogued four of.
            IsSearchable = false,
            SortOrder = source.SortOrder,
            FieldGroupId = null,
            Status = FieldDefinitionStatus.Published,
            CurrentVersionNumber = 1,
            ConcurrencyStamp = Guid.NewGuid(),
            CorrelationId = null,
        };

        // D7 (Step 1.2): Published, backdated to the source's own CreatedAt
        // -- these fields are live in production today; asserting Draft
        // would be a fiction. PublishedBy stays null (no fabricated actor).
        var version = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = source.TenantId,
            FieldDefinitionId = definition.Id,
            VersionNumber = 1,
            ValueType = source.ValueType,
            ConfigJson = null,
            PlaceholderEn = source.PlaceholderEn,
            PlaceholderAr = source.PlaceholderAr,
            Status = FieldVersionStatus.Published,
            EffectiveFromUtc = null,
            EffectiveToUtc = null,
            PublishedAtUtc = source.CreatedAt,
            PublishedBy = null,
            ConcurrencyStamp = Guid.NewGuid(),
            CorrelationId = null,
        };

        var options = _registry.OwnsOptions(source.ValueType)
            ? BuildOptions(source.Options, version.Id, source.TenantId, source.OptionsAr)
            : new List<FieldOption>();

        return new FieldDefinitionBundle(definition, version, options);
    }

    /// <summary>
    /// Mints the positional FieldOption set for a Select field's options string.
    /// Extracted from Build() (Step 1.5 Part A, Task 2) so Step 1.5's Update
    /// dual-write handler can re-mint the EXACT same option shape on every
    /// Update instead of duplicating this loop -- a second drift-prone copy is
    /// the exact class of bug flagged repeatedly in this program's prior
    /// reviews. Pure construction only -- no repository access, no side
    /// effects.
    /// </summary>
    public static IReadOnlyList<FieldOption> BuildOptions(
        string? optionsString,
        Guid fieldVersionId,
        Guid? tenantId,
        string? optionsArString = null
    )
    {
        var options = new List<FieldOption>();
        // Positionally aligned with the English list. A shorter or absent Arabic list is legal --
        // an untranslated option simply gets a null LabelAr and falls back to English at render time,
        // so a tenant can translate some options and not others.
        var arabicLabels = CustomFieldOptionsParser.ParseOptions(optionsArString);

        // Reuses the EXACT parser the live write path validates
        // submitted values against -- no duplicated parsing logic.
        var labels = CustomFieldOptionsParser.ParseOptions(optionsString);
        for (var i = 0; i < labels.Length; i++)
        {
            // D8 (Step 1.2): positional key, not label-derived --
            // collision-free by construction regardless of
            // duplicate/case-variant labels, since position can never
            // collide within one brand-new FieldVersion. LabelEn keeps
            // the raw parsed label verbatim, duplicates included.
            options.Add(
                new FieldOption
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    FieldVersionId = fieldVersionId,
                    Key = $"opt-{i + 1}",
                    LabelEn = labels[i],
                    // Was hardcoded null since Wave 1. This is what actually populates it -- the column
                    // existed the whole time with nothing ever writing to it.
                    LabelAr = i < arabicLabels.Length ? arabicLabels[i] : null,
                    Color = null,
                    IconKey = null,
                    SortOrder = i,
                    Status = FieldOptionStatus.Active,
                    ConcurrencyStamp = Guid.NewGuid(),
                }
            );
        }

        return options;
    }
}
