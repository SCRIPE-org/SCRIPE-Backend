using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Application.Abstractions;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// SCRIPE Data Exchange provider for CRM Opportunities (<c>crm.opportunity</c>).
/// Enforces PD-1 contact gate for Proposal+ stages, CRM.MaxOpportunities quota, and default pipeline stage resolution.
/// </summary>
public sealed partial class CrmOpportunityDataExchangeProvider(
    CRMDbContext db,
    ICrmPipelineRepository pipelineRepository,
    ICrmContactDirectoryReadService contactReadService,
    IFeatureChecker? featureChecker = null,
    ICurrentUser? currentUser = null,
    ICrmRecordVisibilityPolicy? visibilityPolicy = null,
    IRestrictedFieldsResolver? restrictedFieldsResolver = null,
    IIdEncryptionService? idEncryption = null
) : IEntityDataExchangeProvider
{
    public string EntityKey => "crm.opportunity";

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
                Aliases: ["external_id", "deal_code"]
            ),
            new(
                "Title",
                "Deal Title",
                "عنوان الصفقة",
                DataExchangeColumnType.String,
                IsRequired: true,
                IsNullable: false,
                IsNaturalKey: true,
                MaxLength: 240,
                SampleValueEn: "Academy Annual Pitch License",
                Aliases: ["deal_name", "opportunity_name", "name"]
            ),
            new(
                "Account",
                "Commercial Account",
                "الحساب التجاري",
                DataExchangeColumnType.Lookup,
                LookupEntityKey: "crm.account",
                SampleValueEn: "Al-Nassr Sports Holding",
                Aliases: ["account_name", "company"]
            ),
            new(
                "Lead",
                "Origin Lead",
                "العميل المحتمل",
                DataExchangeColumnType.Lookup,
                LookupEntityKey: "crm.lead",
                Aliases: ["lead_title"]
            ),
            new(
                "StageKey",
                "Pipeline Stage Key",
                "مفتاح المرحلة",
                DataExchangeColumnType.String,
                MaxLength: 64,
                SampleValueEn: "default.discovery",
                Aliases: ["stage", "stage_key"]
            ),
            new(
                "DealKind",
                "Deal Type",
                "نوع الصفقة",
                DataExchangeColumnType.Enum,
                AllowedValues: ["NewBusiness", "Expansion", "Renewal", "Services"],
                SampleValueEn: "NewBusiness",
                Aliases: ["deal_kind", "type"]
            ),
            new(
                "EstimatedAmount",
                "Estimated Amount",
                "القيمة التقديرية",
                DataExchangeColumnType.Decimal,
                IsRequired: true,
                IsNullable: false,
                MinValue: 0m,
                SampleValueEn: "150000.00",
                Aliases: ["amount", "value"]
            ),
            new(
                "CurrencyCode",
                "Currency",
                "العملة",
                DataExchangeColumnType.String,
                MaxLength: 3,
                SampleValueEn: "SAR",
                Aliases: ["currency", "currencyCode"]
            ),
            new(
                "ExpectedCloseDate",
                "Expected Close Date",
                "تاريخ الإغلاق المتوقع",
                DataExchangeColumnType.Date,
                SampleValueEn: "2026-12-15",
                Aliases: ["target_close_date", "close_date", "targetCloseDate"]
            ),
            new(
                "Rationale",
                "Summary / Rationale",
                "الملخص التجاري",
                DataExchangeColumnType.String,
                MaxLength: 1000,
                Aliases: ["notes", "description", "directCreateRationale"]
            ),
            new(
                "CompetitorName",
                "Competitor Name",
                "اسم المنافس",
                DataExchangeColumnType.String,
                MaxLength: 160,
                SampleValueEn: "Apex Sports Systems",
                Aliases: ["competitor", "competitor_name"]
            ),
            new(
                "LossReasonCode",
                "Loss Reason Code",
                "رمز سبب الخسارة",
                DataExchangeColumnType.String,
                MaxLength: 64,
                SampleValueEn: "price_mismatch",
                Aliases: ["loss_reason", "loss_reason_code"]
            ),
            new(
                "PrimaryContactRole",
                "Primary Contact Role",
                "دور جهة الاتصال الرئيسية",
                DataExchangeColumnType.String,
                MaxLength: 120,
                SampleValueEn: "Commercial Director",
                Aliases: ["contact_role", "primary_contact_role"]
            ),
            new(
                "SolutionFitConfirmed",
                "Solution Fit Confirmed",
                "تأكيد ملاءمة الحل",
                DataExchangeColumnType.Bool,
                SampleValueEn: "false",
                Aliases: ["solution_fit", "fit_confirmed"]
            ),
            new(
                "DirectCreateSource",
                "Create Source",
                "مصدر الإنشاء",
                DataExchangeColumnType.String,
                MaxLength: 64,
                SampleValueEn: "DataExchange",
                Aliases: ["create_source", "source"]
            ),
            new(
                "ClosedAtUtc",
                "Closed At (UTC)",
                "تاريخ الإغلاق (UTC)",
                DataExchangeColumnType.DateTime,
                IsRequired: false,
                IsNullable: true,
                IsAutoGenerated: true,
                IsMappable: false,
                Direction: DataExchangeFieldDirection.ExportOnly,
                SampleValueEn: "2026-12-20 15:00:00",
                Aliases: ["closed_at", "closed_at_utc"]
            ),
            CrmDataExchangeHelpers.BuildCreatedAtColumn(),
            CrmDataExchangeHelpers.BuildUpdatedAtColumn(),
        ];

        return ValueTask.FromResult(
            new DataExchangeEntityDescriptor(
                EntityKey: EntityKey,
                OwningModule: "CRM",
                DisplayNameEn: "Commercial Opportunities",
                DisplayNameAr: "الفرص والصفقات",
                DescriptionEn: "Import and export sales deals with pipeline stage enforcement and account linking.",
                DescriptionAr: "استيراد وتصدير الصفقات التجارية مع التحقق من مراحل المسار وربط الحسابات.",
                RequiredFeatureKey: "CRM.Enabled",
                ModuleImportFeatureKey: "CRM.DataImport",
                RequiredImportPermission: "crm.opportunities.import",
                RequiredExportPermission: "crm.opportunities.export",
                RequiredCreatePermission: "crm.opportunities.create",
                RequiredUpdatePermission: "crm.opportunities.update",
                RequiredViewPermission: "crm.opportunities.read",
                QuotaResourceType: QuotaResourceTypes.CrmOpportunity,
                SupportsBulkAutoCreateLookup: false,
                SupportsIdentityOnboardingModes: false,
                SupportedModes:
                [
                    DataExchangeImportMode.Insert,
                    DataExchangeImportMode.Update,
                    DataExchangeImportMode.Upsert,
                ],
                ParentEntityKeys: ["crm.account", "crm.lead"],
                Columns: columns,
                QuotaFeatureKey: "CRM.MaxOpportunities"
            )
        );
    }

    public ValueTask<int> GetCurrentUsageCountAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) =>
        new(
            db.Opportunities.IgnoreQueryFilters()
                .AsNoTracking()
                .CountAsync(
                    x =>
                        !x.IsDeleted
                        && x.TenantId == tenantId
                        && x.Status == OpportunityStatus.Open,
                    ct
                )
        );
}
