using System.Reflection;
using AstraFlow.Security;
using Core.Domain.Abstractions;

namespace Core.Application.DataExchange;

public enum DataExchangeImportMode
{
    Insert = 1,
    Update = 2,
    Upsert = 3,
}

public enum DataExchangeColumnType
{
    String = 1,
    Int = 2,
    Decimal = 3,
    Bool = 4,
    Date = 5,
    DateTime = 6,
    Enum = 7,
    Lookup = 8,
    Email = 9,
    Phone = 10,
    CustomField = 11,
    Json = 12,
}

public enum DataExchangeFieldDirection
{
    Both = 1,
    ImportOnly = 2,
    ExportOnly = 3,
    SystemGenerated = 4,
}

public enum DataExchangeIdentityOnboardingMode
{
    StagedPendingInvite = 1,
    ThrottledActivationEmails = 2,
    OneTimeAutoPassword = 3,
}

/// <summary>
/// Immutable hard-denylist and attribute policy blocking secret, credential, token, and internal system fields
/// from ever appearing in export sheets, mapping targets, or import payloads.
/// </summary>
public static class DataExchangeSecurityPolicy
{
    private static readonly HashSet<string> HardDeniedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Password",
        "PasswordHash",
        "PasswordSalt",
        "SecurityStamp",
        "ConcurrencyStamp",
        "SecretKey",
        "ClientSecret",
        "PrivateKey",
        "PublicKey",
        "SigningKey",
        "EncryptionKey",
        "KeyMaterial",
        "ApiKey",
        "ApiKeyHash",
        "WebhookSecret",
        "RefreshToken",
        "AccessToken",
        "TwoFactorSecret",
        "TotpSecret",
        "RecoveryCodes",
        "AccountSetupToken",
        "AccountSetupTokenHash",
        "PasswordResetToken",
        "PasswordResetTokenHash",
        "MagicLinkTokenHash",
        "BackupCodesJson",
        "IsProtected",
        "IsSystemProtectedAdmin",
        "RowVersion",
        "DeletedAt",
        "DeletedBy",
        "IsDeleted",
        "CreatedBy",
        "UpdatedBy",
    };

    private static readonly HashSet<string> ImportDeniedNames = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "CreatedAt",
        "UpdatedAt",
        "ModifiedAt",
        "CreatedAtUtc",
        "UpdatedAtUtc",
    };

    private static readonly string[] HardDeniedSubstrings =
    [
        "password",
        "secret",
        "privatekey",
        "apikey",
        "salt",
        "signingkey",
        "encryptionkey",
        "securitystamp",
        "totp",
        "recoverycode",
        "tokenhash",
        "backupcode",
    ];

    public static bool IsHardDeniedField(string? fieldName, MemberInfo? member = null)
    {
        if (string.IsNullOrWhiteSpace(fieldName))
            return true;

        var trimmed = fieldName.Trim();
        if (DataExchangeInternalKeys.IsInternalKey(trimmed))
            return true;

        if (HardDeniedNames.Contains(trimmed))
            return true;

        var lower = trimmed.ToLowerInvariant();
        foreach (var token in HardDeniedSubstrings)
        {
            if (lower.Contains(token, StringComparison.Ordinal))
                return true;
        }

        if (member is not null)
        {
            if (
                member.GetCustomAttribute<AstraSensitiveAttribute>() is not null
                || member.GetCustomAttribute<AstraRedactAttribute>() is not null
            )
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsImportDeniedField(string? fieldName, MemberInfo? member = null)
    {
        if (IsHardDeniedField(fieldName, member))
            return true;

        return !string.IsNullOrWhiteSpace(fieldName)
            && ImportDeniedNames.Contains(fieldName.Trim());
    }
}

/// <summary>
/// Declarative per-column normalization and parsing transform rules for Data Exchange Studio.
/// All operations execute in deterministic linear time O(n) without user-supplied regexes.
/// </summary>
public sealed record DataExchangeTransformRule(
    bool Trim = true,
    bool Uppercase = false,
    bool Lowercase = false,
    string? DefaultValue = null,
    string? DateFormat = null,
    string? SourceTimeZoneId = null,
    bool CanonicalizeNullTokens = true,
    bool CollapseWhitespace = true,
    bool NormalizeUnicodeCompatibility = true,
    bool StripArabicDiacritics = true,
    bool NormalizeArabicLetters = false,
    string? CaseMode = null,
    bool StripCurrencyAndGrouping = true,
    bool ConvertAccountingNegatives = true,
    string? DefaultCountryDialCode = null,
    bool NormalizeEmailAddress = true,
    string? MultiValueDelimiter = null
);

public sealed record DataExchangeColumnMapping(
    string SourceColumnHeader,
    string TargetFieldKey,
    DataExchangeTransformRule? Transform = null,
    string? ResolveByField = null
);

public sealed record DataExchangeColumnDescriptor(
    string Key,
    string DisplayNameEn,
    string DisplayNameAr,
    DataExchangeColumnType DataType,
    bool IsRequired = false,
    bool IsNullable = true,
    bool IsAutoGenerated = false,
    bool IsMappable = true,
    bool IsNaturalKey = false,
    DataExchangeFieldDirection Direction = DataExchangeFieldDirection.Both,
    int? MaxLength = null,
    decimal? MinValue = null,
    decimal? MaxValue = null,
    IReadOnlyList<string>? AllowedValues = null,
    string? LookupEntityKey = null,
    bool SupportsAutoCreateLookup = false,
    string? SampleValueEn = null,
    string? SampleValueAr = null,
    string? DescriptionEn = null,
    string? DescriptionAr = null,
    IReadOnlyList<string>? Aliases = null
);

public sealed record DataExchangeEntityDescriptor(
    string EntityKey,
    string OwningModule,
    string DisplayNameEn,
    string DisplayNameAr,
    string DescriptionEn,
    string DescriptionAr,
    string RequiredFeatureKey,
    string ModuleImportFeatureKey,
    string RequiredImportPermission,
    string RequiredExportPermission,
    string RequiredCreatePermission,
    string RequiredUpdatePermission,
    string RequiredViewPermission,
    string? QuotaResourceType,
    bool SupportsBulkAutoCreateLookup,
    bool SupportsIdentityOnboardingModes,
    IReadOnlyList<DataExchangeImportMode> SupportedModes,
    IReadOnlyList<string> ParentEntityKeys,
    IReadOnlyList<DataExchangeColumnDescriptor> Columns,
    string? QuotaFeatureKey = null
);

public sealed record DataExchangeRowPayload(
    string SheetName,
    int RowNumber,
    string? ExternalKey,
    Dictionary<string, string?> Values,
    Dictionary<string, Guid> ResolvedLookups,
    int? ParentRowNumber = null,
    string? ParentSheetName = null,
    string? ParentExternalKey = null
);

public sealed record DataExchangeRowValidationError(
    int RowNumber,
    string SheetName,
    string ColumnKey,
    string ErrorCode,
    string ErrorMessage
);

public sealed record DataExchangeRowOutcome(
    int RowNumber,
    bool Success,
    Guid? EntityId,
    bool WasCreated,
    string? ExternalKey,
    string? ErrorCode,
    string? ErrorColumn,
    string? ErrorMessage
);

public sealed record DataExchangeGeneratedCredential(
    int RowNumber,
    string Email,
    string Username,
    [property: AstraSensitive] string OneTimePassword
);

public sealed record DataExchangeChunkResult(
    IReadOnlyList<DataExchangeRowOutcome> Outcomes,
    int ConfirmedNewCount,
    [property: AstraSensitive]
        IReadOnlyList<DataExchangeGeneratedCredential>? EphemeralCredentials = null
);

public sealed record DataExchangeExecutionContext(
    Guid TenantId,
    Guid ActorUserId,
    Guid JobId,
    DataExchangeImportMode Mode,
    IReadOnlySet<string> MappedFields,
    DataExchangeIdentityOnboardingMode OnboardingMode,
    bool AllowCreateMissingLookups,
    string? TimeZoneId,
    CancellationToken CancellationToken
);

public sealed record DataExchangeExportQuery(
    Guid TenantId,
    string? Search,
    IReadOnlyList<string>? SelectedColumns,
    IReadOnlyDictionary<string, string>? Filters,
    IReadOnlySet<string> RestrictedFields,
    int MaxRows = 50_000
);

/// <summary>
/// Implemented cleanly by each SCRIPE module for each entity that participates in SCRIPE Data Exchange Studio.
/// Providers execute inside the caller's authorized tenant + PBAC + FLS + DataScope context.
/// </summary>
public interface IEntityDataExchangeProvider
{
    string EntityKey { get; }

    ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context
    );

    ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    );

    IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
        DataExchangeExportQuery query,
        CancellationToken ct = default
    );

    ValueTask<int> GetCurrentUsageCountAsync(Guid tenantId, CancellationToken ct = default) =>
        ValueTask.FromResult(0);
}
