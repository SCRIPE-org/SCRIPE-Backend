using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;

namespace Venue.Infrastructure.Providers;

/// <summary>
/// Sovereign feature & quota definition provider for the Venue module.
/// Automatically collected by FeatureSeeder on application startup.
/// </summary>
public sealed class VenueFeatureProvider : IModuleFeatureProvider
{
    /// <inheritdoc />
    public string ModuleName => "Venue";

    /// <inheritdoc />
    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            // ── Features (Capability Gates - Boolean) ──
            new(
                "Venue.Enabled",
                "Venue Management",
                "إدارة المنشآت والمرافق",
                "Master license enabling venue, facility, and resource scheduling operations.",
                "الترخيص الأساسي لتشغيل المنشآت والمرافق وجدولة الموارد.",
                "Boolean",
                "false",
                "Venue Operations",
                10
            ),
            new(
                "Venue.AdvancedPricing.Enabled",
                "Advanced Dynamic Pricing",
                "التسعير المتقدم والموسمي",
                "Enables peak hours, weekend multipliers, and dynamic rule-based pricing.",
                "تفعيل أوقات الذروة وتسعير عطلات نهاية الأسبوع والقواعد الديناميكية.",
                "Boolean",
                "false",
                "Venue Operations",
                20
            ),
            new(
                "Venue.OnlinePayments.Enabled",
                "Online Payment Checkout",
                "بوابات الدفع الإلكتروني",
                "Enables payment gateway integration for automated booking checkout.",
                "تفعيل الربط مع بوابات الدفع الإلكتروني للحجز والتحصيل التلقائي.",
                "Boolean",
                "false",
                "Venue Operations",
                30
            ),
            new(
                "Venue.SplitBilling.Enabled",
                "Split Billing Among Players",
                "تقسيم الفواتير بين اللاعبين",
                "Enables splitting booking fees and shared payment links among participants.",
                "تفعيل تقسيم رسوم الحجز وروابط الدفع المشتركة بين اللاعبين.",
                "Boolean",
                "false",
                "Venue Operations",
                40
            ),
            new(
                "Venue.CustomForms.Enabled",
                "Custom Booking Forms & Waivers",
                "نماذج الحجز والإقرارات المخصصة",
                "Enables custom intake questionnaires and liability waiver acceptance during checkout.",
                "تفعيل نماذج الاستبيانات المخصصة والموافقات القانونية أثناء الحجز.",
                "Boolean",
                "false",
                "Venue Operations",
                50
            ),
            new(
                "Venue.GuestExperience.Enabled",
                "No-App Guest Experience",
                "تجربة حجز الضيوف بدون تطبيق",
                "Enables secure, no-app guest reservation management links for customers.",
                "تفعيل روابط إدارة حجوزات الضيوف بشكل آمن ودون الحاجة لتسجيل حساب أو تحميل تطبيق.",
                "Boolean",
                "false",
                "Venue Operations",
                55
            ),
            // ── Quotas (Numeric Limits) ──
            new(
                "Venue.MaxFacilities",
                "Max Operating Facilities",
                "الحد الأقصى للمنشآت والمواقع",
                "Maximum number of distinct physical facility locations or clubs the tenant can operate.",
                "أقصى عدد للمنشآت أو الفروع الرياضية التي يمكن تشغيلها.",
                "Numeric",
                "1",
                "Venue Quotas",
                60
            ),
            new(
                "Venue.MaxBookableResources",
                "Max Bookable Resources / Spaces",
                "الحد الأقصى للموارد والمساحات القابلة للحجز",
                "Maximum count of individual bookable resources, spaces, or zones across all facilities.",
                "أقصى عدد للموارد أو المساحات القابلة للحجز عبر كافة المنشآت.",
                "Numeric",
                "4",
                "Venue Quotas",
                70
            ),
            new(
                "Venue.MaxReservationsPerMonth",
                "Max Reservations Per Month",
                "الحد الأقصى للحجوزات الشهرية",
                "Monthly quota cap on confirmed reservations across all resources.",
                "أقصى عدد للحجوزات المؤكدة المسموح بها شهرياً.",
                "Numeric",
                "100",
                "Venue Quotas",
                80
            ),
            new(
                "Venue.MaxActiveHolds",
                "Max Concurrent Active Holds",
                "الحد الأقصى لعمليات الحجز المؤقت المتزامنة",
                "Maximum count of simultaneous in-flight holds before confirmation or expiry.",
                "أقصى عدد لعمليات الحجز المؤقت قيد الانتظار في وقت واحد.",
                "Numeric",
                "5",
                "Venue Quotas",
                90
            ),
            new(
                "Venue.MaxBookingDaysInAdvance",
                "Max Booking Window (Days in Advance)",
                "نافذة الحجز المسبق (أيام مقدماً)",
                "Maximum days into the future customers or members are allowed to reserve a slot.",
                "أقصى عدد أيام في المستقبل يُسمح بالحجز المسبق خلالها.",
                "Numeric",
                "14",
                "Venue Quotas",
                100
            ),
        ];
}
