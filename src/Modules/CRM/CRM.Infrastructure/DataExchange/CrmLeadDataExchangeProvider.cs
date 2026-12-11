using Core.Application.Abstractions;
using Core.Application.DataExchange;
using CRM.Application.Abstractions;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// SCRIPE Data Exchange provider for CRM Leads (<c>crm.lead</c>).
/// Supports Insert, Update, Upsert, CRM.MaxLeads quota tracking, and FieldMask PATCH updates.
/// </summary>
public sealed partial class CrmLeadDataExchangeProvider(
    CRMDbContext db,
    ICurrentUser? currentUser = null,
    ICrmRecordVisibilityPolicy? visibilityPolicy = null,
    IRestrictedFieldsResolver? restrictedFieldsResolver = null,
    IIdEncryptionService? idEncryption = null
) : IEntityDataExchangeProvider
{
    public string EntityKey => "crm.lead";

    public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        IReadOnlyList<DataExchangeColumnDescriptor> columns =
        [
            CrmDataExchangeHelpers.BuildIdColumn(),
            new(
                "ExternalKey",
                "Legacy Reference Key",
                "المفتاح المرجعي",
                DataExchangeColumnType.String,
                MaxLength: 200,
                Aliases: ["external_id", "legacy_id", "ref"]
            ),
            new(
                "Title",
                "Lead Title",
                "عنوان العميل المحتمل",
                DataExchangeColumnType.String,
                IsRequired: true,
                IsNullable: false,
                MaxLength: 200,
                SampleValueEn: "Al-Hilal Club Academy Expansion",
                SampleValueAr: "توسعة أكاديمية نادي الهلال",
                Aliases: ["lead_title", "subject", "name"]
            ),
            new(
                "FirstName",
                "First Name",
                "الاسم الأول",
                DataExchangeColumnType.String,
                MaxLength: 100,
                SampleValueEn: "Tariq",
                Aliases: ["first_name"]
            ),
            new(
                "LastName",
                "Last Name",
                "الاسم الأخير",
                DataExchangeColumnType.String,
                MaxLength: 100,
                SampleValueEn: "Al-Harbi",
                Aliases: ["last_name"]
            ),
            new(
                "CompanyName",
                "Company / Organization",
                "الشركة / المنظمة",
                DataExchangeColumnType.String,
                MaxLength: 200,
                SampleValueEn: "Crescent Sports Co.",
                Aliases: ["company", "organization"]
            ),
            new(
                "Email",
                "Email Address",
                "البريد الإلكتروني",
                DataExchangeColumnType.Email,
                IsNaturalKey: true,
                MaxLength: 254,
                SampleValueEn: "tariq@crescent.sa",
                Aliases: ["email_address", "mail"]
            ),
            new(
                "Phone",
                "Phone Number",
                "رقم الهاتف",
                DataExchangeColumnType.Phone,
                MaxLength: 50,
                SampleValueEn: "+966501234567",
                Aliases: ["mobile", "phone_number", "tel"]
            ),
            new(
                "Source",
                "Lead Source",
                "مصدر العميل",
                DataExchangeColumnType.String,
                MaxLength: 100,
                SampleValueEn: "Website",
                Aliases: ["lead_source", "channel"]
            ),
            new(
                "EstimatedValue",
                "Estimated Value",
                "القيمة التقديرية",
                DataExchangeColumnType.Decimal,
                MinValue: 0m,
                SampleValueEn: "75000.00",
                Aliases: ["value", "amount"]
            ),
            new(
                "Currency",
                "Currency",
                "العملة",
                DataExchangeColumnType.String,
                MaxLength: 3,
                SampleValueEn: "SAR",
                Aliases: ["currency_code"]
            ),
            new(
                "Status",
                "Lead Status",
                "حالة العميل المحتمل",
                DataExchangeColumnType.Enum,
                AllowedValues: ["New", "Working", "Qualified", "Disqualified"],
                SampleValueEn: "New",
                Aliases: ["lead_status"]
            ),
            new(
                "Notes",
                "Notes",
                "ملاحظات",
                DataExchangeColumnType.String,
                MaxLength: 4000,
                SampleValueEn: "Interested in 6 indoor courts",
                Aliases: ["comments", "description"]
            ),
            new(
                "QualificationDecision",
                "Qualification Decision",
                "قرار التأهيل",
                DataExchangeColumnType.Enum,
                AllowedValues: ["Qualified", "Disqualified"],
                SampleValueEn: "Qualified",
                Aliases: ["qualification_decision", "decision"]
            ),
            new(
                "QualificationNotes",
                "Qualification Notes",
                "ملاحظات التأهيل",
                DataExchangeColumnType.String,
                MaxLength: 2000,
                SampleValueEn: "Verified commercial sponsor authority.",
                Aliases: ["qualification_notes"]
            ),
            new(
                "DisqualificationReasonCode",
                "Disqualification Reason Code",
                "رمز سبب الاستبعاد",
                DataExchangeColumnType.String,
                MaxLength: 100,
                SampleValueEn: "no_budget",
                Aliases: ["disqualification_reason_code", "dq_code"]
            ),
            new(
                "DisqualificationReason",
                "Disqualification Reason",
                "سبب الاستبعاد",
                DataExchangeColumnType.String,
                MaxLength: 2000,
                SampleValueEn: "Budget deferred to next fiscal year.",
                Aliases: ["disqualification_reason", "dq_reason"]
            ),
            new(
                "QualifiedAtUtc",
                "Qualified At (UTC)",
                "تاريخ التأهيل (UTC)",
                DataExchangeColumnType.DateTime,
                IsRequired: false,
                IsNullable: true,
                IsAutoGenerated: true,
                IsMappable: false,
                Direction: DataExchangeFieldDirection.ExportOnly,
                SampleValueEn: "2026-10-05 09:30:00",
                Aliases: ["qualified_at", "qualified_at_utc"]
            ),
            new(
                "DisqualifiedAtUtc",
                "Disqualified At (UTC)",
                "تاريخ الاستبعاد (UTC)",
                DataExchangeColumnType.DateTime,
                IsRequired: false,
                IsNullable: true,
                IsAutoGenerated: true,
                IsMappable: false,
                Direction: DataExchangeFieldDirection.ExportOnly,
                SampleValueEn: "2026-10-06 11:00:00",
                Aliases: ["disqualified_at", "disqualified_at_utc"]
            ),
            new(
                "ConvertedAtUtc",
                "Converted At (UTC)",
                "تاريخ التحويل (UTC)",
                DataExchangeColumnType.DateTime,
                IsRequired: false,
                IsNullable: true,
                IsAutoGenerated: true,
                IsMappable: false,
                Direction: DataExchangeFieldDirection.ExportOnly,
                SampleValueEn: "2026-10-10 16:45:00",
                Aliases: ["converted_at", "converted_at_utc"]
            ),
            CrmDataExchangeHelpers.BuildCreatedAtColumn(),
            CrmDataExchangeHelpers.BuildUpdatedAtColumn(),
        ];

        return ValueTask.FromResult(
            new DataExchangeEntityDescriptor(
                EntityKey: EntityKey,
                OwningModule: "CRM",
                DisplayNameEn: "Commercial Leads",
                DisplayNameAr: "العملاء المحتملون",
                DescriptionEn: "Import and export prospective CRM leads with natural-key deduplication on Email.",
                DescriptionAr: "استيراد وتصدير العملاء المحتملين مع منع التكرار عبر البريد الإلكتروني.",
                RequiredFeatureKey: "CRM.Enabled",
                ModuleImportFeatureKey: "CRM.DataImport",
                RequiredImportPermission: "crm.leads.import",
                RequiredExportPermission: "crm.leads.export",
                RequiredCreatePermission: "crm.leads.create",
                RequiredUpdatePermission: "crm.leads.update",
                RequiredViewPermission: "crm.leads.read",
                QuotaResourceType: QuotaResourceTypes.CrmLead,
                SupportsBulkAutoCreateLookup: false,
                SupportsIdentityOnboardingModes: false,
                SupportedModes:
                [
                    DataExchangeImportMode.Insert,
                    DataExchangeImportMode.Update,
                    DataExchangeImportMode.Upsert,
                ],
                ParentEntityKeys: [],
                Columns: columns,
                QuotaFeatureKey: "CRM.MaxLeads"
            )
        );
    }

    public ValueTask<int> GetCurrentUsageCountAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) =>
        new(
            db.Leads.IgnoreQueryFilters()
                .AsNoTracking()
                .CountAsync(
                    x => !x.IsDeleted && x.TenantId == tenantId && x.Status != LeadStatus.Converted,
                    ct
                )
        );
}
