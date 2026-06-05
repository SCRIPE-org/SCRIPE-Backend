using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

// ═══════════════════════════════════════════════════════════════════════════
//  MOCK MARKETING FEATURE PROVIDER  —  Development / Testing Only
//
//  Declares marketing-only features that appear on plan cards and comparison
//  tables but are NOT enforced at runtime (IsMarketingOnly = true).
//  Think: "24/7 Support", "Dedicated Account Manager", "SLA Guarantee", etc.
//
//  These features use display label overrides at the edition level to show
//  custom text like "24/7 Priority Support" or "99.99% SLA" per edition.
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>Marketing features (display-only, not enforced at runtime).</summary>
public sealed class MockMarketingFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Marketing";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
    [
        // ── Support & SLA ──
        new("Marketing.Support.Level", "Support Level", "مستوى الدعم",
            "Customer support tier (marketing display)", null, "String", "Community",
            "Support", 2000, IsMarketingOnly: true),

        new("Marketing.Support.ResponseTime", "Response Time", "وقت الاستجابة",
            "Guaranteed response time SLA (marketing display)", null, "String", "72h",
            "Support", 2001, IsMarketingOnly: true),

        new("Marketing.Support.Channels", "Support Channels", "قنوات الدعم",
            "Available support channels (marketing display)", null, "String", "Email",
            "Support", 2002, IsMarketingOnly: true),

        new("Marketing.SLA.Uptime", "Uptime SLA", "اتفاقية مستوى الخدمة",
            "Guaranteed uptime percentage (marketing display)", null, "String", "99.5%",
            "Support", 2003, IsMarketingOnly: true),

        // ── Onboarding & Success ──
        new("Marketing.Onboarding.Type", "Onboarding", "التأهيل",
            "Onboarding assistance type (marketing display)", null, "String", "Self-serve",
            "Services", 2100, IsMarketingOnly: true),

        new("Marketing.AccountManager", "Account Manager", "مدير حساب",
            "Dedicated account manager availability (marketing display)", null, "Boolean", "false",
            "Services", 2101, IsMarketingOnly: true),

        new("Marketing.Training.Sessions", "Training Sessions", "جلسات تدريبية",
            "Number of training sessions included (marketing display)", null, "String", "0",
            "Services", 2102, IsMarketingOnly: true),

        // ── Data & Compliance ──
        new("Marketing.DataRetention", "Data Retention", "الاحتفاظ بالبيانات",
            "Data retention period (marketing display)", null, "String", "30 days",
            "Data", 2200, IsMarketingOnly: true),

        new("Marketing.Backup.Frequency", "Backup Frequency", "تكرار النسخ الاحتياطي",
            "Backup frequency (marketing display)", null, "String", "Weekly",
            "Data", 2201, IsMarketingOnly: true),

        new("Marketing.SSO.Enabled", "SSO Integration", "تكامل SSO",
            "Single Sign-On integration (marketing display)", null, "Boolean", "false",
            "Security", 2300, IsMarketingOnly: true),
    ];
}
