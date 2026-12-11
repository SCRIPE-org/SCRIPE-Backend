using System.Globalization;
using Core.Application.DataExchange;
using Core.Application.Documents;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace CustomFields.Application.Services;

/// <summary>
/// Builds canonical <see cref="ReportDocumentModel"/> payloads for CustomFields definitions
/// and stored-values reports, preserving exact column ordering, bilingual EN/AR headers,
/// and inert text / OWASP CSV neutralization.
/// </summary>
public static class CustomFieldsReportModelBuilder
{
    public static readonly string[] DefinitionHeaders =
    [
        "Entity type",
        "Key",
        "Label (EN)",
        "Label (AR)",
        "Value type",
        "Required",
        "Active",
        "Sort order",
        "Options (EN)",
        "Options (AR)",
        "Sensitivity",
        "Included in exports",
        "Validator",
        "Validator parameter",
        "Placeholder (EN)",
        "Placeholder (AR)",
        "Scope",
        "Created (UTC)",
    ];

    public static readonly string[] ValueHeaders =
    [
        "Entity type",
        "Record",
        "Record ID",
        "Field key",
        "Field ID",
        "Label (EN)",
        "Label (AR)",
        "Value type",
        "Sensitivity",
        "Value",
    ];

    public static ReportDocumentModel BuildDefinitionsModel(
        IReadOnlyList<CustomField> visibleDefinitions,
        string? entityTypeKey,
        string locale,
        string? actorDisplay,
        CoreDocumentFormat format
    )
    {
        var isAr =
            !string.IsNullOrWhiteSpace(locale)
            && locale.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase);

        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col("Entity type", "Entity type", "نوع الكيان", ReportColumnKind.Text, 1.1f),
            Col("Key", "Key", "المفتاح", ReportColumnKind.Text, 1.0f, bold: true),
            Col("Label (EN)", "Label (EN)", "التسمية (EN)", ReportColumnKind.Text, 1.1f),
            Col("Label (AR)", "Label (AR)", "التسمية (AR)", ReportColumnKind.Text, 1.1f),
            Col("Value type", "Value type", "نوع القيمة", ReportColumnKind.Text, 0.9f),
            Col("Required", "Required", "مطلوب", ReportColumnKind.Text, 0.6f),
            Col("Active", "Active", "نشط", ReportColumnKind.Text, 0.6f),
            Col("Sort order", "Sort order", "الترتيب", ReportColumnKind.Number, 0.7f, right: true),
            Col("Options (EN)", "Options (EN)", "الخيارات (EN)"),
            Col("Options (AR)", "Options (AR)", "الخيارات (AR)"),
            Col("Sensitivity", "Sensitivity", "الحساسية", ReportColumnKind.StatusBadge, 0.8f),
            Col(
                "Included in exports",
                "Included in exports",
                "مشمول في التصدير",
                ReportColumnKind.Text,
                0.7f
            ),
            Col("Validator", "Validator", "أداة التحقق", ReportColumnKind.Text, 0.8f),
            Col("Validator parameter", "Validator parameter", "معامل التحقق"),
            Col("Placeholder (EN)", "Placeholder (EN)", "النص التوضيحي (EN)"),
            Col("Placeholder (AR)", "Placeholder (AR)", "النص التوضيحي (AR)"),
            Col("Scope", "Scope", "النطاق", ReportColumnKind.Text, 0.8f),
            Col(
                "Created (UTC)",
                "Created (UTC)",
                "تاريخ الإنشاء (UTC)",
                ReportColumnKind.DateTime,
                1.1f
            ),
        ];

        var neutralizeForTextFormat = format is CoreDocumentFormat.Csv or CoreDocumentFormat.Tsv;
        string Cell(string? v) => neutralizeForTextFormat ? Clean(v) : (v ?? string.Empty);

        var rows = visibleDefinitions
            .Select(d =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["Entity type"] = Cell(d.EntityTypeKey),
                        ["Key"] = Cell(d.Key),
                        ["Label (EN)"] = Cell(d.LabelEn),
                        ["Label (AR)"] = Cell(d.LabelAr),
                        ["Value type"] = d.ValueType.ToString(),
                        ["Required"] = d.IsRequired ? "Yes" : "No",
                        ["Active"] = d.IsActive ? "Yes" : "No",
                        ["Sort order"] = d.SortOrder.ToString(CultureInfo.InvariantCulture),
                        ["Options (EN)"] = Cell(d.Options),
                        ["Options (AR)"] = Cell(d.OptionsAr),
                        ["Sensitivity"] = d.Sensitivity.ToString(),
                        ["Included in exports"] = d.IsExportable ? "Yes" : "No",
                        ["Validator"] = d.ValidatorKind?.ToString() ?? string.Empty,
                        ["Validator parameter"] = Cell(d.ValidatorParam),
                        ["Placeholder (EN)"] = Cell(d.PlaceholderEn),
                        ["Placeholder (AR)"] = Cell(d.PlaceholderAr),
                        ["Scope"] = d.TenantId is null ? "Platform" : "Organisation",
                        ["Created (UTC)"] = d.CreatedAt.ToString("u", CultureInfo.InvariantCulture),
                    }
            )
            .ToList();

        var distinctTypes = visibleDefinitions
            .Select(d => d.EntityTypeKey)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
        var requiredCount = visibleDefinitions.Count(d => d.IsRequired);

        var filters = new List<KeyValuePair<string, string>>();
        if (!string.IsNullOrWhiteSpace(entityTypeKey))
            filters.Add(new(isAr ? "نوع الكيان" : "Entity Type", entityTypeKey));

        return new ReportDocumentModel(
            ReportKey: "custom-fields.definitions",
            ArtifactClass: DocumentArtifactClass.StructuredDataExport,
            Title: isAr ? "تعريفات الحقول المخصصة" : "Custom Field Definitions Export",
            GeneratedAtUtc: DateTime.UtcNow,
            Subtitle: isAr
                ? "تكوين الحقول المرئية للمستخدم مع تطبيق تقييد الحقول (FLS)"
                : "Visible custom field schema definitions with Tier-1 FLS enforcement",
            CategoryBadge: isAr ? "التكوين • الحقول المخصصة" : "SCHEMA • CUSTOM FIELDS",
            ScopeBadgeLabel: string.IsNullOrWhiteSpace(entityTypeKey)
                ? (isAr ? "كافة الكيانات المصرح بها" : "All Authorized Entity Types")
                : entityTypeKey,
            GeneratedByDisplay: actorDisplay,
            AppliedFilters: filters,
            KpiCards:
            [
                new(
                    isAr ? "الحقول المرئية" : "Visible Definitions",
                    visibleDefinitions.Count.ToString("N0", CultureInfo.InvariantCulture),
                    isAr ? "بعد تطبيق قيود FLS" : "After Tier-1 FLS filtering",
                    NexusDocumentPalette.InfoHex,
                    true
                ),
                new(
                    isAr ? "أنواع الكيانات" : "Entity Types",
                    distinctTypes.ToString("N0", CultureInfo.InvariantCulture),
                    isAr ? "الكيانات المشمولة" : "Covered entity types",
                    NexusDocumentPalette.LightAccentTextHex,
                    true
                ),
                new(
                    isAr ? "الحقول الإلزامية" : "Required Fields",
                    requiredCount.ToString("N0", CultureInfo.InvariantCulture),
                    isAr ? "مفروضة عند الإنشاء/التعديل" : "Mandatory on entity forms",
                    NexusDocumentPalette.WarningHex,
                    true
                ),
            ],
            Sections:
            [
                new ReportTableSection(
                    isAr ? "تعريفات الحقول" : "Custom field definitions",
                    cols,
                    rows,
                    EmptyMessage: isAr ? "لا توجد تعريفات مرئية" : "No visible field definitions"
                ),
            ],
            Footnotes:
            [
                isAr
                    ? "تم استبعاد الحقول المقيدة على مستوى الكيان تلقائياً من الملف."
                    : "Restricted fields per owner entity type have been omitted from this export.",
            ],
            Orientation: DocumentOrientation.Landscape
        );
    }

    public static ReportDocumentModel BuildValuesModel(
        IReadOnlyList<CustomFieldValueExportRow> exportRows,
        string entityTypeKey,
        string locale,
        string? actorDisplay,
        CoreDocumentFormat format
    )
    {
        var isAr =
            !string.IsNullOrWhiteSpace(locale)
            && locale.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase);

        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col("Entity type", "Entity type", "نوع الكيان", ReportColumnKind.Text, 1.0f),
            Col("Record", "Record", "السجل", ReportColumnKind.Text, 1.3f, bold: true),
            Col("Record ID", "Record ID", "معرف السجل", ReportColumnKind.Text, 1.1f),
            Col("Field key", "Field key", "مفتاح الحقل", ReportColumnKind.Text, 1.0f),
            Col("Field ID", "Field ID", "معرف الحقل", ReportColumnKind.Text, 1.1f),
            Col("Label (EN)", "Label (EN)", "التسمية (EN)", ReportColumnKind.Text, 1.1f),
            Col("Label (AR)", "Label (AR)", "التسمية (AR)", ReportColumnKind.Text, 1.1f),
            Col("Value type", "Value type", "نوع القيمة", ReportColumnKind.Text, 0.8f),
            Col("Sensitivity", "Sensitivity", "الحساسية", ReportColumnKind.StatusBadge, 0.8f),
            Col("Value", "Value", "القيمة", ReportColumnKind.Text, 1.4f),
        ];

        var neutralizeForTextFormat = format is CoreDocumentFormat.Csv or CoreDocumentFormat.Tsv;
        string Cell(string? v) => neutralizeForTextFormat ? Clean(v) : (v ?? string.Empty);

        var rows = exportRows
            .Select(r =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["Entity type"] = Cell(r.EntityTypeKey),
                        ["Record"] = Cell(r.RecordLabel),
                        ["Record ID"] = Cell(r.RecordId),
                        ["Field key"] = Cell(r.FieldKey),
                        ["Field ID"] = Cell(r.FieldId),
                        ["Label (EN)"] = Cell(r.LabelEn),
                        ["Label (AR)"] = Cell(r.LabelAr),
                        ["Value type"] = r.ValueType,
                        ["Sensitivity"] = r.Sensitivity,
                        ["Value"] = Cell(r.Value),
                    }
            )
            .ToList();

        var distinctRecords = exportRows
            .Select(r => r.RecordId)
            .Distinct(StringComparer.Ordinal)
            .Count();
        var distinctFields = exportRows
            .Select(r => r.FieldKey)
            .Distinct(StringComparer.Ordinal)
            .Count();

        return new ReportDocumentModel(
            ReportKey: "custom-fields.values",
            ArtifactClass: DocumentArtifactClass.StructuredDataExport,
            Title: isAr ? "قيم الحقول المخصصة المخزنة" : "Custom Field Values Export",
            GeneratedAtUtc: DateTime.UtcNow,
            Subtitle: isAr
                ? $"قيم الكيان {entityTypeKey} مع عزل السجلات وتقييد الحقول السرية"
                : $"Scoped stored values for {entityTypeKey} with Tier-1 FLS & sensitivity masking",
            CategoryBadge: isAr ? "البيانات • الحقول المخصصة" : "VALUES • CUSTOM FIELDS",
            ScopeBadgeLabel: entityTypeKey,
            GeneratedByDisplay: actorDisplay,
            AppliedFilters: [new(isAr ? "نوع الكيان" : "Entity Type", entityTypeKey)],
            KpiCards:
            [
                new(
                    isAr ? "الصفوف المصدرة" : "Exported Cells",
                    exportRows.Count.ToString("N0", CultureInfo.InvariantCulture),
                    isAr ? "سجل × حقل" : "Owner × visible field rows",
                    NexusDocumentPalette.InfoHex,
                    true
                ),
                new(
                    isAr ? "عدد السجلات" : "Owner Records",
                    distinctRecords.ToString("N0", CultureInfo.InvariantCulture),
                    isAr ? "ضمن نطاق صلاحية القراءة" : "Scoped owner records",
                    NexusDocumentPalette.SuccessHex,
                    distinctRecords > 0
                ),
                new(
                    isAr ? "الحقول الظاهرة" : "Visible Fields",
                    distinctFields.ToString("N0", CultureInfo.InvariantCulture),
                    isAr ? "بعد تصفية الحساسية وFLS" : "After FLS & sensitivity gates",
                    NexusDocumentPalette.LightAccentTextHex,
                    true
                ),
            ],
            Sections:
            [
                new ReportTableSection(
                    isAr ? "قيم الحقول المخصصة" : "Custom field values",
                    cols,
                    rows,
                    EmptyMessage: isAr ? "لا توجد قيم مسجلة" : "No custom field values found"
                ),
            ],
            Footnotes:
            [
                isAr
                    ? "جميع المعرفات مشفرة والحقول المقيدة أو السرية بدون صلاحية مستبعدة."
                    : "All record and field IDs are encrypted; restricted and unauthorized sensitive fields are excluded.",
            ],
            Orientation: DocumentOrientation.Landscape
        );
    }

    private static string Clean(string? value) =>
        string.IsNullOrEmpty(value)
            ? string.Empty
            : CsvFormulaGuard.Neutralize(CsvFormulaGuard.StripBidiControls(value));

    private static ReportColumnSpec Col(
        string key,
        string en,
        string ar,
        ReportColumnKind kind = ReportColumnKind.Text,
        float w = 1f,
        bool right = false,
        bool bold = false
    ) => new(key, en, ar, kind, RelativeWidth: w, AlignRight: right, IsBold: bold);
}
