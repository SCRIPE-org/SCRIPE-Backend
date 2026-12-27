using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using CRM.Application.Abstractions;
using CRM.Infrastructure.Persistence;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// SCRIPE Data Exchange provider for CRM Commercial Contacts (<c>crm.contact</c>).
/// Parent dependency on <c>crm.account</c> for topological multi-sheet migration.
/// </summary>
public sealed class CrmContactDataExchangeProvider(
    CRMDbContext db,
    ICrmContactDirectoryReadService contactReadService,
    ICrmContactDirectoryWriteFacade? contactWriteFacade = null,
    ICurrentUser? currentUser = null,
    ICrmRecordVisibilityPolicy? visibilityPolicy = null,
    IRestrictedFieldsResolver? restrictedFieldsResolver = null
) : IEntityDataExchangeProvider
{
    public string EntityKey => "crm.contact";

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
                Aliases: ["external_id", "contact_code"]
            ),
            new(
                "FullNameEn",
                "Full Name (EN)",
                "الاسم الكامل (EN)",
                DataExchangeColumnType.String,
                IsRequired: true,
                IsNullable: false,
                MaxLength: 200,
                SampleValueEn: "Layla Al-Mansour",
                Aliases: ["full_name", "name", "contact_name"]
            ),
            new(
                "FullNameAr",
                "Full Name (AR)",
                "الاسم الكامل (AR)",
                DataExchangeColumnType.String,
                MaxLength: 200,
                SampleValueAr: "ليلى المنصور",
                Aliases: ["name_ar"]
            ),
            new(
                "Email",
                "Email Address",
                "البريد الإلكتروني",
                DataExchangeColumnType.Email,
                IsNaturalKey: true,
                MaxLength: 256,
                SampleValueEn: "layla@nassr.sa",
                Aliases: ["email_address"]
            ),
            new(
                "Phone",
                "Phone Number",
                "رقم الهاتف",
                DataExchangeColumnType.Phone,
                MaxLength: 40,
                SampleValueEn: "+966559998877",
                Aliases: ["phone_number", "mobile"]
            ),
            new(
                "PrimaryAccount",
                "Primary Account",
                "الحساب الرئيسي",
                DataExchangeColumnType.Lookup,
                LookupEntityKey: "crm.account",
                SampleValueEn: "Al-Nassr Sports Holding",
                Aliases: ["account", "account_name", "company"]
            ),
            new(
                "JobTitleSnapshot",
                "Job Title",
                "المسمى الوظيفي",
                DataExchangeColumnType.String,
                MaxLength: 120,
                SampleValueEn: "Head of Partnerships",
                Aliases: ["job_title", "title"]
            ),
            new(
                "DepartmentName",
                "Department",
                "القسم",
                DataExchangeColumnType.String,
                MaxLength: 120,
                SampleValueEn: "Commercial",
                Aliases: ["department"]
            ),
            new(
                "CommercialNotes",
                "Notes",
                "ملاحظات",
                DataExchangeColumnType.String,
                MaxLength: 2000,
                Aliases: ["notes"]
            ),
            new(
                "IsActive",
                "Active",
                "نشط",
                DataExchangeColumnType.Bool,
                SampleValueEn: "true",
                Aliases: ["is_active", "active"]
            ),
            CrmDataExchangeHelpers.BuildCreatedAtColumn(),
            CrmDataExchangeHelpers.BuildUpdatedAtColumn(),
        ];

        return ValueTask.FromResult(
            new DataExchangeEntityDescriptor(
                EntityKey: EntityKey,
                OwningModule: "CRM",
                DisplayNameEn: "Commercial Contacts",
                DisplayNameAr: "جهات الاتصال التجارية",
                DescriptionEn: "Import and export CRM commercial contacts with parent Account linking.",
                DescriptionAr: "استيراد وتصدير جهات الاتصال التجارية وربطها بالحساب الرئيسي.",
                RequiredFeatureKey: "CRM.Enabled",
                ModuleImportFeatureKey: "CRM.DataImport",
                RequiredImportPermission: "crm.contacts.import",
                RequiredExportPermission: "crm.contacts.export",
                RequiredCreatePermission: "crm.contacts.create",
                RequiredUpdatePermission: "crm.contacts.update",
                RequiredViewPermission: "crm.contacts.read",
                QuotaResourceType: null,
                SupportsBulkAutoCreateLookup: false,
                SupportsIdentityOnboardingModes: false,
                SupportedModes:
                [
                    DataExchangeImportMode.Insert,
                    DataExchangeImportMode.Update,
                    DataExchangeImportMode.Upsert,
                ],
                ParentEntityKeys: ["crm.account"],
                Columns: columns
            )
        );
    }

    public ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context
    )
    {
        var errs = new List<DataExchangeRowValidationError>();
        var fullNameEn = CrmDataExchangeHelpers.GetValue(row.Values, "FullNameEn");
        var emailRaw = CrmDataExchangeHelpers.GetValue(row.Values, "Email");
        var hasUpdateKey =
            context.Mode == DataExchangeImportMode.Update
            && (
                row.ResolvedLookups.ContainsKey("ExternalKey")
                || !string.IsNullOrWhiteSpace(row.ExternalKey)
                || !string.IsNullOrWhiteSpace(emailRaw)
                || (
                    CrmDataExchangeHelpers.GetValue(row.Values, "Id") is { } idStr
                    && Guid.TryParse(idStr, out _)
                )
            );

        if (context.Mode != DataExchangeImportMode.Update && string.IsNullOrWhiteSpace(fullNameEn))
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "FullNameEn",
                    "REQUIRED_FIELD",
                    "FullNameEn is required."
                )
            );
        else if (
            context.Mode == DataExchangeImportMode.Update
            && string.IsNullOrWhiteSpace(fullNameEn)
            && !hasUpdateKey
        )
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "FullNameEn",
                    "MISSING_MATCH_KEY",
                    "Update mode requires FullNameEn, Email, Id, or ExternalKey."
                )
            );

        if (emailRaw is not null && !CrmDataExchangeHelpers.IsValidEmailAddress(emailRaw, 256))
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "Email",
                    "INVALID_EMAIL",
                    $"Email '{emailRaw}' is invalid."
                )
            );

        if (
            CrmDataExchangeHelpers.GetValue(row.Values, "Phone") is { } phoneRaw
            && !CrmDataExchangeHelpers.TryValidatePhoneNumber(
                phoneRaw,
                40,
                out var phoneErrCode,
                out var phoneErrMsg
            )
        )
        {
            errs.Add(CrmDataExchangeHelpers.Error(row, "Phone", phoneErrCode, phoneErrMsg));
        }

        if (
            CrmDataExchangeHelpers.GetValue(row.Values, "IsActive") is { } activeRaw
            && !CrmDataExchangeHelpers.TryParseBool(activeRaw, out _)
        )
            errs.Add(
                CrmDataExchangeHelpers.Error(
                    row,
                    "IsActive",
                    "INVALID_BOOLEAN",
                    "IsActive must be true or false."
                )
            );

        return ValueTask.FromResult<IReadOnlyList<DataExchangeRowValidationError>>(errs);
    }

    public ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    ) =>
        CrmContactImportChunkExecutor.ExecuteChunkAsync(
            db,
            contactReadService,
            contactWriteFacade,
            EntityKey,
            rows,
            context,
            currentUser,
            visibilityPolicy,
            restrictedFieldsResolver
        );

    public IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
        DataExchangeExportQuery query,
        CancellationToken ct = default
    ) =>
        CrmContactExportHelper.ExportRowsAsync(
            db,
            contactReadService,
            query,
            currentUser,
            visibilityPolicy,
            ct
        );
}
