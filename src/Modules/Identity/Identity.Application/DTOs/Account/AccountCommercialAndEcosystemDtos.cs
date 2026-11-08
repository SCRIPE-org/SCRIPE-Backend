namespace Identity.Application.DTOs.Account;

/// <summary>
/// 3-State feature entitlement row for /account/plan:
/// AllowedActive | ClubOwnsRequestRole | LockedUpgrade.
/// </summary>
public sealed record AccountFeatureEntitlementItemDto(
    string FeatureCode,
    string FeatureName,
    string ModulePillar,
    string State,
    string RequiredEdition,
    string? RequiredRolePermission
);

/// <summary>
/// Live quota consumption gauge item for /account/plan.
/// Supports -1 for Unlimited (∞).
/// </summary>
public sealed record AccountQuotaGaugeDto(
    string QuotaCode,
    string Label,
    long CurrentUsage,
    long LimitValue,
    bool IsUnlimited,
    int UsagePercent
);

/// <summary>
/// Response for GET /api/v1/account/plan.
/// </summary>
public sealed record AccountPlanSliceDto(
    string EditionName,
    string EditionCode,
    string ContractStatus,
    string BillingCadence,
    DateTime ContractStartsAtUtc,
    DateTime ContractExpiresAtUtc,
    int DaysRemaining,
    int ContractProgressPercent,
    string SeatLicenseType,
    string SupportSlaTier,
    string SupportVerificationPin,
    DateTime SupportPinExpiresAtUtc,
    IReadOnlyList<string> ActiveAddOns,
    IReadOnlyList<AccountFeatureEntitlementItemDto> FeaturesMatrix,
    IReadOnlyList<AccountQuotaGaugeDto> Quotas
);

/// <summary>
/// Request payload for POST /api/v1/account/plan.
/// </summary>
public sealed record CreateAccountPlanActionRequest(
    string ActionType,
    string? TargetFeatureCode = null,
    string? Justification = null
);

/// <summary>
/// Executive scouting/travel expense or guardian invoice item for /account/billing.
/// </summary>
public sealed record AccountBillingLedgerItemDto(
    string Id,
    string Category,
    string Description,
    decimal AmountUsd,
    string Currency,
    string Status,
    DateTime OccurredAtUtc,
    string? ReceiptNumber
);

/// <summary>
/// Response for GET /api/v1/account/billing.
/// </summary>
public sealed record AccountBillingSliceDto(
    string CorporateCardLast4,
    string CardHolderName,
    decimal MonthlyLimitUsd,
    decimal MonthlySpentUsd,
    decimal FacilityCreditBalanceUsd,
    IReadOnlyList<AccountBillingLedgerItemDto> Expenses,
    IReadOnlyList<AccountBillingLedgerItemDto> Invoices
);

/// <summary>
/// Request payload for POST /api/v1/account/billing.
/// </summary>
public sealed record CreateAccountBillingItemRequest(
    string Category,
    string Description,
    decimal AmountUsd,
    string Currency = "USD"
);

/// <summary>
/// Personal Access Token (PAT) item DTO (never exposes raw token hash).
/// </summary>
public sealed record AccountPatItemDto(
    Guid Id,
    string Name,
    string TokenPrefix,
    IReadOnlyList<string> Scopes,
    DateTime CreatedAtUtc,
    DateTime? ExpiresAtUtc,
    DateTime? LastUsedAtUtc,
    string? LastUsedIp
);

/// <summary>
/// SSH or GPG public key DTO.
/// </summary>
public sealed record AccountSshKeyItemDto(
    Guid Id,
    string Title,
    string KeyType,
    string FingerprintSha256,
    DateTime CreatedAtUtc,
    DateTime? LastUsedAtUtc
);

/// <summary>
/// Personal HMAC-SHA256 webhook DTO.
/// </summary>
public sealed record AccountWebhookItemDto(
    Guid Id,
    string Name,
    string TargetUrl,
    IReadOnlyList<string> SubscribedEvents,
    DateTime CreatedAtUtc,
    DateTime? LastDeliveryAtUtc,
    int? LastDeliveryStatusCode
);

/// <summary>
/// Response for GET /api/v1/account/integrations.
/// </summary>
public sealed record AccountIntegrationsSliceDto(
    IReadOnlyList<AccountPatItemDto> PersonalAccessTokens,
    IReadOnlyList<AccountSshKeyItemDto> SshKeys,
    IReadOnlyList<AccountWebhookItemDto> Webhooks,
    string CalDavFeedUrl,
    bool HasActiveCalDavToken,
    IReadOnlyList<string> ConnectedSsoProviders
);

/// <summary>
/// Request payload for POST /api/v1/account/integrations.
/// </summary>
public sealed record CreateAccountIntegrationItemRequest(
    string IntegrationType,
    string? Name = null,
    IReadOnlyList<string>? Scopes = null,
    int? ExpiresInDays = null,
    string? KeyType = null,
    string? PublicKeyMaterial = null,
    string? TargetUrl = null,
    IReadOnlyList<string>? SubscribedEvents = null
);

/// <summary>
/// Response for POST /api/v1/account/integrations (includes one-time raw secret when creating a PAT or Webhook).
/// </summary>
public sealed record CreateAccountIntegrationItemResponse(
    Guid Id,
    string IntegrationType,
    string? OneTimePlaintextSecret
);
