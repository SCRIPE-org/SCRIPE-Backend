using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Providers;

/// <summary>
/// Impersonation, authentication method, MFA, passkey, and session security feature declarations.
/// </summary>
public sealed partial class IdentityFeatureProvider : IModuleFeatureProvider
{
    private static IReadOnlyList<FeatureDefinition> GetSecurityFeatures() =>
        [
            // ── Security ──
            new(
                "Identity.Impersonation.Enabled",
                "Impersonation",
                "انتحال الصفة",
                "Allow admin impersonation capability",
                null,
                "Boolean",
                "false",
                "Security",
                140
            ),
            new(
                "Identity.DrillDown.Enabled",
                "Drill-Down",
                "التصفح العميق للمستأجرين",
                "Allow drilling down into child tenant data",
                null,
                "Boolean",
                "false",
                "Security",
                141
            ),
            new(
                "Identity.BulkOperations.Enabled",
                "Bulk Operations",
                "العمليات بالجملة",
                "Allow bulk activate/deactivate/delete operations",
                null,
                "Boolean",
                "false",
                "Modules",
                142
            ),
            new(
                "Identity.CascadeDelete.Enabled",
                "Cascade Delete",
                "الحذف المتسلسل",
                "Allow cascade deletion of tenant and all descendants",
                null,
                "Boolean",
                "false",
                "Security",
                143
            ),
            new(
                "Identity.Require2FA",
                "Require 2FA",
                "تفعيل المصادقة الثنائية",
                "Force two-factor authentication for all admins",
                null,
                "Boolean",
                "false",
                "Security",
                144
            ),
            new(
                "Identity.PasswordPolicy.MinLength",
                "Min Password Length",
                "الحد الأدنى لطول كلمة المرور",
                "Minimum password length requirement",
                null,
                "Numeric",
                "8",
                "Security",
                145
            ),
            new(
                "Identity.Login.MaxAttempts",
                "Max Login Attempts",
                "الحد الأقصى لمحاولات الدخول",
                "Maximum failed login attempts before lockout",
                null,
                "Numeric",
                "5",
                "Security",
                146
            ),
            new(
                "Identity.Session.TimeoutMinutes",
                "Session Timeout (min)",
                "مهلة الجلسة (دقائق)",
                "Session timeout in minutes",
                null,
                "Numeric",
                "60",
                "Configuration",
                147
            ),
            new(
                "Identity.Session.MaxConcurrent",
                "Max Concurrent Sessions",
                "الحد الأقصى للجلسات المتزامنة",
                "Maximum concurrent sessions per admin (-1 = unlimited)",
                null,
                "Numeric",
                "5",
                "Configuration",
                148
            ),
            new(
                "Identity.SecurityPage.Enabled",
                "Security Page",
                "صفحة الأمان",
                "Enable security dashboard (login history, active sessions)",
                null,
                "Boolean",
                "false",
                "Modules",
                149
            ),
            new(
                "Identity.VacationDelegation",
                "Vacation Delegation",
                "تفويض الإجازات",
                "Allow configuring vacation delegation for governance",
                null,
                "Boolean",
                "false",
                "Security",
                145
            ),
            new(
                "Identity.2FA.Enabled",
                "Two-Factor Auth",
                "المصادقة الثنائية",
                "Enable two-factor authentication (TOTP enable/disable/confirm)",
                null,
                "Boolean",
                "false",
                "Security",
                150
            ),
            new(
                "Identity.ExternalLogin.Enabled",
                "External Login",
                "تسجيل دخول خارجي",
                "Allow login via external providers (Google, Microsoft, etc.)",
                null,
                "Boolean",
                "false",
                "Security",
                151
            ),
            // ── Identity Providers (SSO / OIDC Client) ──
            new(
                "Identity.IdentityProviders.Enabled",
                "Identity Providers (SSO)",
                "موفرو الهوية (SSO)",
                "Enable configuring external OIDC/SAML identity providers for SSO login",
                null,
                "Boolean",
                "false",
                "Modules",
                152
            ),
            new(
                "Identity.IdentityProviders.MaxPerTenant",
                "Max Identity Providers",
                "الحد الأقصى لموفري الهوية",
                "Maximum identity providers per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                153
            ),
            // ── OAuth Applications (OIDC Server) ──
            new(
                "Identity.OAuthApps.Enabled",
                "OAuth Applications",
                "تطبيقات OAuth",
                "Enable registering OAuth/OIDC client applications that authenticate via SCRIPE",
                null,
                "Boolean",
                "false",
                "Modules",
                154
            ),
            new(
                "Identity.OAuthApps.MaxPerTenant",
                "Max OAuth Apps",
                "الحد الأقصى لتطبيقات OAuth",
                "Maximum OAuth applications per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                155
            ),
        ];
}
