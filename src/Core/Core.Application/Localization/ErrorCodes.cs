namespace Core.Application.Localization;

/// <summary>
/// Machine-readable error codes for consistent API error responses.
/// These codes are language-independent, stable across API versions, and never change.
///
/// Clients can use these codes to:
///   1. Show custom UI per error type (e.g. display a "forgot password?" link for AUTH_INVALID_CREDENTIALS)
///   2. Look up their own translations if they prefer client-side localization
///   3. Programmatically handle specific errors in automated integrations
///
/// Format: {CATEGORY}_{SPECIFIC_ERROR}
///
/// Follows RFC 9457 ProblemDetails + Google AIP-193 error model.
/// </summary>
public static class ErrorCodes
{
    // ──────────────────────────────────────────────
    //  Authentication
    // ──────────────────────────────────────────────

    /// <summary>Invalid username or password</summary>
    public const string InvalidCredentials = "AUTH_INVALID_CREDENTIALS";

    /// <summary>Account locked due to failed attempts</summary>
    public const string AccountLocked = "AUTH_ACCOUNT_LOCKED";

    /// <summary>JWT token has expired</summary>
    public const string TokenExpired = "AUTH_TOKEN_EXPIRED";

    /// <summary>User lacks required permission</summary>
    public const string Unauthorized = "AUTH_UNAUTHORIZED";

    /// <summary>No authentication token provided</summary>
    public const string NotAuthenticated = "AUTH_NOT_AUTHENTICATED";

    /// <summary>Access to resource is forbidden</summary>
    public const string Forbidden = "AUTH_FORBIDDEN";

    /// <summary>Refresh token is invalid or expired</summary>
    public const string InvalidRefreshToken = "AUTH_INVALID_REFRESH_TOKEN";

    /// <summary>Write operation is forbidden during an administrator impersonation session</summary>
    public const string ImpersonationWriteForbidden = "AUTH_IMPERSONATION_WRITE_FORBIDDEN";

    /// <summary>Account must change its temporary or expired password before accessing general resources</summary>
    public const string MustChangePassword = "MUST_CHANGE_PASSWORD";

    /// <summary>Account must enroll in two-factor authentication or passkeys before accessing general resources</summary>
    public const string MfaEnrollmentRequired = "MFA_ENROLLMENT_REQUIRED";

    // ──────────────────────────────────────────────
    //  Entity Operations
    // ──────────────────────────────────────────────

    /// <summary>Entity was not found</summary>
    public const string NotFound = "ENTITY_NOT_FOUND";

    /// <summary>Entity already exists (duplicate)</summary>
    public const string AlreadyExists = "ENTITY_ALREADY_EXISTS";

    /// <summary>Encrypted ID is malformed or invalid</summary>
    public const string InvalidId = "ENTITY_INVALID_ID";

    /// <summary>Delete operation failed</summary>
    public const string DeleteFailed = "ENTITY_DELETE_FAILED";

    /// <summary>Concurrency conflict during update</summary>
    public const string ConcurrencyConflict = "ENTITY_CONCURRENCY_CONFLICT";

    /// <summary>Cannot delete or archive an entity while it still owns active child records</summary>
    public const string HasDependentChildren = "ENTITY_HAS_DEPENDENT_CHILDREN";

    /// <summary>Operation rejected because it conflicts with the entity's current state</summary>
    public const string OperationConflict = "ENTITY_OPERATION_CONFLICT";

    // ──────────────────────────────────────────────
    //  Validation
    // ──────────────────────────────────────────────

    /// <summary>One or more validation errors occurred</summary>
    public const string ValidationFailed = "VALIDATION_FAILED";

    /// <summary>Required field is missing</summary>
    public const string Required = "VALIDATION_REQUIRED";

    /// <summary>Field exceeds maximum length</summary>
    public const string MaxLength = "VALIDATION_MAX_LENGTH";

    /// <summary>Field is below minimum length</summary>
    public const string MinLength = "VALIDATION_MIN_LENGTH";

    /// <summary>Field value is outside allowed range</summary>
    public const string Range = "VALIDATION_RANGE";

    /// <summary>Invalid email format</summary>
    public const string InvalidEmail = "VALIDATION_INVALID_EMAIL";

    /// <summary>Field value does not match required format/pattern</summary>
    public const string InvalidFormat = "VALIDATION_INVALID_FORMAT";

    /// <summary>Field value must be unique</summary>
    public const string Unique = "VALIDATION_UNIQUE";

    /// <summary>Local wall-clock time does not exist in the given timezone (DST spring-forward gap)</summary>
    public const string NonexistentLocalTime = "VALIDATION_NONEXISTENT_LOCAL_TIME";

    /// <summary>Timezone id is not a recognized IANA identifier</summary>
    public const string InvalidTimezone = "VALIDATION_INVALID_TIMEZONE";

    /// <summary>Assigning this parent would create a composition cycle (a resource cannot be its own ancestor)</summary>
    public const string CompositionCycle = "VALIDATION_COMPOSITION_CYCLE";

    /// <summary>Structured startup landing target token is syntactically invalid or unauthorized</summary>
    public const string InvalidLandingTarget = "VALIDATION_INVALID_LANDING_TARGET";

    /// <summary>Cannot mutate the immutable slug of a built-in system menu item</summary>
    public const string MenuSystemSlugImmutable = "MENU_SYSTEM_SLUG_IMMUTABLE";

    // ──────────────────────────────────────────────
    //  Password
    // ──────────────────────────────────────────────

    /// <summary>Password does not meet minimum length</summary>
    public const string PasswordMinLength = "PASSWORD_MIN_LENGTH";

    /// <summary>Password must contain uppercase letter</summary>
    public const string PasswordUppercase = "PASSWORD_UPPERCASE";

    /// <summary>Password must contain lowercase letter</summary>
    public const string PasswordLowercase = "PASSWORD_LOWERCASE";

    /// <summary>Password must contain digit</summary>
    public const string PasswordDigit = "PASSWORD_DIGIT";

    /// <summary>Password must contain special character</summary>
    public const string PasswordSpecial = "PASSWORD_SPECIAL";

    /// <summary>Current password is incorrect</summary>
    public const string PasswordIncorrect = "PASSWORD_INCORRECT";

    /// <summary>Password exceeds maximum permitted length</summary>
    public const string PasswordMaxLength = "PASSWORD_MAX_LENGTH";

    /// <summary>Password matches a known breached or common password</summary>
    public const string PasswordBreached = "PASSWORD_BREACHED";

    /// <summary>Password matches a recently used password within history policy</summary>
    public const string PasswordHistoryReuse = "PASSWORD_HISTORY_REUSE";

    /// <summary>Password contains personal or workspace identifiers</summary>
    public const string PasswordContainsPersonalInfo = "PASSWORD_CONTAINS_PERSONAL_INFO";

    // ──────────────────────────────────────────────
    //  Quota / Limits
    // ──────────────────────────────────────────────

    /// <summary>Resource quota has been exceeded</summary>
    public const string QuotaExceeded = "QUOTA_EXCEEDED";

    /// <summary>Required feature is not enabled for this tenant's edition</summary>
    public const string FeatureDisabled = "FEATURE_DISABLED";

    /// <summary>Downgrade would cause resource overflow</summary>
    public const string DowngradeOverflow = "SUBSCRIPTION_DOWNGRADE_OVERFLOW";

    /// <summary>Rate limit exceeded</summary>
    public const string RateLimitExceeded = "RATE_LIMIT_EXCEEDED";

    // ──────────────────────────────────────────────
    //  Tenant
    // ──────────────────────────────────────────────

    /// <summary>Access denied to tenant resource</summary>
    public const string TenantAccessDenied = "TENANT_ACCESS_DENIED";

    /// <summary>Tenant settings not found</summary>
    public const string TenantNoSettings = "TENANT_NO_SETTINGS";

    /// <summary>Cannot switch to invalid tenant context</summary>
    public const string TenantInvalidContext = "TENANT_INVALID_CONTEXT";

    /// <summary>Tenant isolation policy (application write guard or database RLS) rejected the operation</summary>
    public const string TenantIsolationViolation = "TENANT_ISOLATION_VIOLATION";

    // ──────────────────────────────────────────────
    //  File Operations
    // ──────────────────────────────────────────────

    /// <summary>File type is not allowed</summary>
    public const string FileTypeNotAllowed = "FILE_TYPE_NOT_ALLOWED";

    /// <summary>File exceeds maximum size</summary>
    public const string FileTooLarge = "FILE_TOO_LARGE";

    /// <summary>File upload failed</summary>
    public const string FileUploadFailed = "FILE_UPLOAD_FAILED";

    // ──────────────────────────────────────────────
    //  System
    // ──────────────────────────────────────────────

    /// <summary>Unexpected internal server error</summary>
    public const string InternalError = "SYSTEM_INTERNAL_ERROR";

    /// <summary>Service is temporarily unavailable</summary>
    public const string ServiceUnavailable = "SYSTEM_SERVICE_UNAVAILABLE";

    /// <summary>A mandatory module dependency is not registered/deployed</summary>
    public const string ModuleDependencyUnavailable = "SYSTEM_MODULE_DEPENDENCY_UNAVAILABLE";

    /// <summary>A lookup provider cannot safely enforce the caller's search scope</summary>
    public const string LookupScopeUnavailable = "ENTITY_LOOKUP_SCOPE_UNAVAILABLE";

    // ──────────────────────────────────────────────
    //  Two-Factor Authentication
    // ──────────────────────────────────────────────

    /// <summary>2FA is not enabled for this account</summary>
    public const string TwoFactorNotEnabled = "2FA_NOT_ENABLED";

    /// <summary>2FA is already enabled</summary>
    public const string TwoFactorAlreadyEnabled = "2FA_ALREADY_ENABLED";

    /// <summary>Invalid 2FA verification code</summary>
    public const string TwoFactorInvalidCode = "2FA_INVALID_CODE";

    /// <summary>2FA setup has not been initiated</summary>
    public const string TwoFactorSetupRequired = "2FA_SETUP_REQUIRED";

    /// <summary>2FA code is required</summary>
    public const string TwoFactorCodeRequired = "2FA_CODE_REQUIRED";

    /// <summary>2FA code was already used</summary>
    public const string TwoFactorCodeAlreadyUsed = "2FA_CODE_ALREADY_USED";

    /// <summary>2FA setup has not been initiated yet</summary>
    public const string TwoFactorNotInitiated = "2FA_NOT_INITIATED";

    /// <summary>OTP code is invalid or expired</summary>
    public const string OtpInvalidOrExpired = "OTP_INVALID_OR_EXPIRED";

    // ──────────────────────────────────────────────
    //  Session
    // ──────────────────────────────────────────────

    /// <summary>Session has already been revoked</summary>
    public const string SessionAlreadyRevoked = "SESSION_ALREADY_REVOKED";

    /// <summary>Invalid or missing refresh token</summary>
    public const string SessionInvalidToken = "SESSION_INVALID_TOKEN";

    /// <summary>Token has been revoked</summary>
    public const string SessionRevoked = "SESSION_REVOKED";

    /// <summary>Token has expired</summary>
    public const string SessionExpired = "SESSION_EXPIRED";

    /// <summary>Invalid token</summary>
    public const string InvalidToken = "AUTH_INVALID_TOKEN";

    /// <summary>Token has been revoked</summary>
    public const string TokenRevoked = "AUTH_TOKEN_REVOKED";

    /// <summary>Account is deactivated</summary>
    public const string AccountDeactivated = "AUTH_ACCOUNT_DEACTIVATED";

    /// <summary>Account has not been activated yet — setup email pending</summary>
    public const string AccountNotActivated = "AUTH_ACCOUNT_NOT_ACTIVATED";

    /// <summary>Invalid password</summary>
    public const string InvalidPassword = "AUTH_INVALID_PASSWORD";

    // ──────────────────────────────────────────────
    //  Role
    // ──────────────────────────────────────────────

    /// <summary>Cannot delete or modify system roles</summary>
    public const string RoleSystemProtected = "ROLE_SYSTEM_PROTECTED";

    /// <summary>Role already assigned to admin</summary>
    public const string RoleAlreadyAssigned = "ROLE_ALREADY_ASSIGNED";

    /// <summary>Insufficient role priority</summary>
    public const string RoleInsufficientPriority = "ROLE_INSUFFICIENT_PRIORITY";

    /// <summary>Cannot assign permission the user doesn't have</summary>
    public const string PermissionEscalation = "ROLE_PERMISSION_ESCALATION";

    // ──────────────────────────────────────────────
    //  Admin
    // ──────────────────────────────────────────────

    /// <summary>Cannot impersonate an inactive admin</summary>
    public const string AdminCannotImpersonate = "ADMIN_CANNOT_IMPERSONATE";

    /// <summary>Cannot deactivate a protected admin</summary>
    public const string AdminProtected = "ADMIN_PROTECTED";

    // ──────────────────────────────────────────────
    //  Tenant (extended)
    // ──────────────────────────────────────────────

    /// <summary>System admins do not have tenant settings</summary>
    public const string TenantNoSettingsForSystem = "TENANT_NO_SETTINGS_FOR_SYSTEM";

    /// <summary>Unknown entity type</summary>
    public const string UnknownEntityType = "ENTITY_UNKNOWN_TYPE";

    // ──────────────────────────────────────────────
    //  Field-Level Security
    // ──────────────────────────────────────────────

    /// <summary>Write rejected because it touches a field restricted for the caller's role</summary>
    public const string FieldRestricted = "FIELD_RESTRICTED";

    // ──────────────────────────────────────────────
    //  Billing
    // ──────────────────────────────────────────────

    /// <summary>No Stripe customer ID found on subscription</summary>
    public const string BillingNoCustomer = "BILLING_NO_CUSTOMER";

    /// <summary>No active Stripe subscription for this tenant</summary>
    public const string BillingNoStripeSubscription = "BILLING_NO_STRIPE_SUBSCRIPTION";

    /// <summary>No pending subscription found — assign an edition first</summary>
    public const string BillingNoPendingSubscription = "BILLING_NO_PENDING_SUBSCRIPTION";

    /// <summary>No pricing configured for this edition/currency/billing cycle</summary>
    public const string BillingEditionPriceNotFound = "BILLING_EDITION_PRICE_NOT_FOUND";

    /// <summary>Stripe subscription cancellation failed</summary>
    public const string BillingCancelFailed = "BILLING_CANCEL_FAILED";

    // ──────────────────────────────────────────────
    //  Commercial Settlement
    // ──────────────────────────────────────────────

    /// <summary>Native SCRIPE Finance settlement is not deployed or enabled for this tenant</summary>
    public const string CommercialNativeFinanceUnavailable =
        "COMMERCIAL_NATIVE_FINANCE_UNAVAILABLE";

    /// <summary>External settlement cannot be used while native SCRIPE Finance is active for this tenant</summary>
    public const string CommercialExternalSettlementConflict =
        "COMMERCIAL_EXTERNAL_SETTLEMENT_CONFLICT";

    /// <summary>Free non-commercial settlement is only permitted when the total amount is zero</summary>
    public const string CommercialFreeSettlementRequiresZeroTotal =
        "COMMERCIAL_FREE_SETTLEMENT_REQUIRES_ZERO_TOTAL";
}
