using Core.Application.Abstractions.Seeding;

namespace DataTransfer.Infrastructure.Providers;

/// <summary>
/// DataTransfer module feature provider.
/// </summary>
public sealed class DataTransferFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "DataTransfer";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            new(
                "DataTransfer.Access",
                "Data Exchange Studio Access",
                "الوصول إلى استوديو تبادل البيانات",
                "Enable SCRIPE Data Exchange Studio for interactive schema-aware import, export, and templates.",
                "تفعيل استوديو تبادل البيانات للاستيراد والتصدير والقوالب الذكية.",
                "Boolean",
                "false",
                "Data Exchange",
                1400
            ),
            new(
                "DataTransfer.Import",
                "Spreadsheet Import Engine",
                "محرك استيراد الجداول",
                "Allow validating, mapping, and bulk-importing XLSX, CSV, and TSV datasets.",
                "السماح بالتحقق والربط والاستيراد الجماعي لملفات XLSX وCSV وTSV.",
                "Boolean",
                "false",
                "Data Exchange",
                1401
            ),
            new(
                "DataTransfer.Export",
                "Spreadsheet Export Engine",
                "محرك تصدير الجداول",
                "Allow formula-guarded, field-security-filtered XLSX and CSV dataset exports.",
                "السماح بتصدير البيانات بصيغ XLSX وCSV مع حماية الصيغ وأمان الحقول.",
                "Boolean",
                "false",
                "Data Exchange",
                1402
            ),
            new(
                "DataTransfer.MultiSheetMigration",
                "Multi-Sheet Tenant Migration Workbooks",
                "دفاتر الترحيل متعددة الأوراق",
                "Enable topological parent-child multi-sheet migration workbooks with cascade diagnostics.",
                "تفعيل الترحيل الهرمي متعدد الأوراق مع تشخيص التبعيات المتسلسلة.",
                "Boolean",
                "false",
                "Data Exchange",
                1403
            ),
        ];
}
