using System.Globalization;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.DTOs;
using CustomFields.Application.Abstractions;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;

namespace CustomFields.Application.Queries;

/// <summary>
/// Partial implementation of <see cref="ExportCustomFieldValuesQueryHandler"/> containing row transformation and formatting logic.
/// </summary>
public sealed partial class ExportCustomFieldValuesQueryHandler
{
    /// <summary>
    /// Builds flattened export rows across all specified owner entities and custom field definitions.
    /// </summary>
    private List<CustomFieldValueExportRow> BuildExportRows(
        string entityTypeKey,
        IReadOnlyList<EntityLookupItem> ownerItems,
        IReadOnlyList<CustomField> definitions,
        bool useCutover,
        Dictionary<Guid, Dictionary<Guid, EntityFieldValue>> entityValuesByOwner,
        Dictionary<Guid, Dictionary<Guid, CustomFieldValue>> valuesByOwner
    )
    {
        var exportRows = new List<CustomFieldValueExportRow>(ownerItems.Count * definitions.Count);
        foreach (var owner in ownerItems)
        {
            if (useCutover)
            {
                var fieldMap =
                    entityValuesByOwner.GetValueOrDefault(owner.Id)
                    ?? new Dictionary<Guid, EntityFieldValue>();
                foreach (var definition in definitions)
                {
                    var scalar = ProjectScalar(
                        definition,
                        fieldMap.GetValueOrDefault(definition.Id)
                    );
                    exportRows.Add(BuildRow(entityTypeKey, owner, definition, scalar));
                }
            }
            else
            {
                var fieldMap =
                    valuesByOwner.GetValueOrDefault(owner.Id)
                    ?? new Dictionary<Guid, CustomFieldValue>();
                foreach (var definition in definitions)
                {
                    var scalar = ProjectScalar(
                        definition,
                        fieldMap.GetValueOrDefault(definition.Id)
                    );
                    exportRows.Add(BuildRow(entityTypeKey, owner, definition, scalar));
                }
            }
        }

        return exportRows;
    }

    /// <summary>
    /// Instantiates an individual export row from owner metadata, field definition, and projected scalar.
    /// </summary>
    private CustomFieldValueExportRow BuildRow(
        string entityTypeKey,
        EntityLookupItem owner,
        CustomField definition,
        object? scalar
    ) =>
        new(
            entityTypeKey,
            owner.DisplayName,
            _idEncryption.Encrypt(owner.Id),
            definition.Key,
            _idEncryption.Encrypt(definition.Id),
            definition.LabelEn,
            definition.LabelAr,
            definition.ValueType.ToString(),
            definition.Sensitivity.ToString(),
            FormatValue(scalar)
        );

    /// <summary>
    /// Projects a scalar value from a legacy CustomFieldValue using the registered value type handler.
    /// Masks values as "••••••••" when sensitivity is Confidential or Restricted.
    /// </summary>
    private object? ProjectScalar(CustomField definition, CustomFieldValue? value)
    {
        if (
            value is null
            || !_registry.TryGet(definition.ValueType, out var handler)
            || handler is null
        )
        {
            return null;
        }

        var scalar = handler.Project(value.ToReader());
        if (
            definition.Sensitivity >= CustomFields.Domain.Enums.FieldSensitivity.Confidential
            && scalar is not null
            && !string.IsNullOrEmpty(scalar.ToString())
        )
        {
            return "••••••••";
        }

        return scalar;
    }

    /// <summary>
    /// Projects a scalar value from a typed EntityFieldValue using the registered value type handler.
    /// Masks values as "••••••••" when sensitivity is Confidential or Restricted.
    /// </summary>
    private object? ProjectScalar(CustomField definition, EntityFieldValue? value)
    {
        if (
            value is null
            || !_registry.TryGet(definition.ValueType, out var handler)
            || handler is null
        )
        {
            return null;
        }

        var scalar = handler.Project(value.ToReader());
        if (
            definition.Sensitivity >= CustomFields.Domain.Enums.FieldSensitivity.Confidential
            && scalar is not null
            && !string.IsNullOrEmpty(scalar.ToString())
        )
        {
            return "••••••••";
        }

        return scalar;
    }

    /// <summary>
    /// Renders a projected scalar as plain display text, never a typed value -- see
    /// <see cref="ICustomFieldValueExportService"/> for why the writer must never see anything but
    /// strings.
    ///
    /// <para>
    /// Most of the 22 value types project to a plain scalar (<c>string</c>/<c>bool</c>/<c>decimal</c>/
    /// date) and are handled by name. The handful that project to a small record
    /// (<c>EntityReferenceProjection</c> for Reference/File/Image/UserReference, <c>CurrencyValue</c>,
    /// <c>DateTimeZoneValue</c>, <c>RichTextProjection</c>) fall through to the JSON fallback: safe
    /// (JSON text can never begin with a formula-triggering character after ClosedXML's own escaping,
    /// and the cell is written through <c>SetText</c> regardless of its first character), inspectable,
    /// and never throws -- which matters here specifically because one bad value must not sink an
    /// export of thousands of unrelated rows.
    /// </para>
    /// </summary>
    private static string FormatValue(object? scalar) =>
        scalar switch
        {
            null => string.Empty,
            string s => s,
            bool b => b ? "Yes" : "No",
            DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateTime dt => dt.ToString("u", CultureInfo.InvariantCulture),
            TimeOnly t => t.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            IEnumerable<string> many => string.Join("\n", many),
            _ => JsonSerializer.Serialize(scalar, scalar.GetType()),
        };

    /// <summary>
    /// Same belt-and-braces filename guard as
    /// <see cref="ExportCustomFieldDefinitionsQueryHandler"/>'s own copy -- entity-type keys are
    /// registry-controlled, not user input, but a filename reaches a <c>Content-Disposition</c> header.
    /// </summary>
    private static string Sanitize(string key) =>
        new(key.Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.').ToArray());
}
