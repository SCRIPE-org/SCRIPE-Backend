using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Front-desk and medical departmental role template definitions for development seeding.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static IReadOnlyList<(
        string Suffix,
        string NameEn,
        string NameAr,
        string DescEn,
        string DescAr,
        Func<Permission, bool> Selector
    )> GetFrontDeskAndMedRoleTemplates() =>
        [
            // Front Desk & Guest Services
            (
                "FRONT_DESK",
                "Front Desk Receptionist Lead",
                "مسؤول الاستقبال وخدمة الأعضاء",
                "Welcomes athletes, registers contacts, and processes daily check-ins without delete authority",
                "استقبال الزوار واللاعبين وتسجيل جهات الاتصال وإجراءات الحضور اليومي",
                p =>
                    (
                        (
                            p.Resource == "contacts"
                            || p.Resource == "person-profiles"
                            || p.Resource == "contact-points"
                        ) && (p.Action == "view" || p.Action == "create" || p.Action == "update")
                    )
                    || (p.Resource == "venue-dashboard" && p.Action == "view")
                    || (p.Resource == "facilities" && p.Action == "view")
                    || (
                        p.Resource == "reservations"
                        && (p.Action == "view" || p.Action == "create" || p.Action == "checkin")
                    )
            ),
            (
                "RECEPTION_AM",
                "Morning Desk Clerk",
                "موظف الاستقبال الصباحي",
                "Handles early morning check-ins and member arrivals",
                "استقبال التدريبات الصباحية والحضور المبكر للأعضاء",
                p =>
                    (p.Resource == "reservations" && (p.Action == "view" || p.Action == "checkin"))
                    || (
                        (p.Resource == "contacts" || p.Resource == "contact-points")
                        && p.Action == "view"
                    )
            ),
            (
                "RECEPTION_PM",
                "Evening Desk Clerk",
                "موظف الاستقبال المسائي",
                "Handles prime-time evening reservations and guest entries",
                "إدارة حجوزات الفترة المسائية وتسجيل دخول المشتركين",
                p =>
                    (p.Resource == "reservations" && (p.Action == "view" || p.Action == "checkin"))
                    || (
                        (p.Resource == "contacts" || p.Resource == "contact-points")
                        && p.Action == "view"
                    )
            ),
            (
                "MEMBERSHIP_DESK",
                "Member Concierge & Onboarding",
                "أخصائي شؤون العضويات والاشتراكات",
                "Registers new athlete profiles, parent details, and membership inquiries",
                "تسجيل ملفات الأعضاء واللاعبين الجدد واستفسارات الاشتراك",
                p =>
                    (
                        p.Resource == "contacts"
                        || p.Resource == "person-profiles"
                        || p.Resource == "contact-points"
                    ) && (p.Action == "view" || p.Action == "create" || p.Action == "update")
            ),
            (
                "VIP_RELATIONS",
                "VIP & Executive Suite Liaison",
                "مسؤول العلاقات العامة وكبار الشخصيات",
                "Coordinates VIP lounge access, executive private matches, and member hospitality",
                "تنسيق ضيافة المنصات والمقصورات الرئيسية والحجوزات الخاصة لكبار الزوار",
                p =>
                    (
                        p.Resource == "contacts"
                        || p.Resource == "person-profiles"
                        || p.Resource == "reservations"
                    )
                    && p.Action == "view"
            ),
            (
                "CUSTOMER_CARE",
                "Customer Experience & Grievance Officer",
                "أخصائي تجربة الأعضاء وحل الشكاوى",
                "Processes member feedback, rating reviews, and service resolution tickets",
                "متابعة مقترحات وشكاوى الأعضاء وتقييمات جودة الخدمات والملاعب",
                p =>
                    (p.Resource == "contacts" || p.Resource == "contact-points")
                    && (p.Action == "view" || p.Action == "update")
            ),
            (
                "CALL_CENTER",
                "Booking Inquiries & Support Agent",
                "ممثل مركز الاتصال وخدمة الحجوزات",
                "Answers inbound phone booking queries, checks availability, and reserves slots",
                "الرد على استفسارات الحجوزات الهاتفية والتحقق من التوفر وحجز المواعيد",
                p =>
                    (p.Resource == "reservations" || p.Resource == "facilities")
                    && (p.Action == "view" || p.Action == "create")
            ),
            // Sports Medicine & Performance
            (
                "HEAD_PHYSIO",
                "Chief Physiotherapist",
                "رئيس قسم العلاج الطبيعي والتأهيل",
                "Oversees player medical assessments, rehabilitation schedules, and injury evaluations",
                "الإشراف على الفحوصات الطبية وبرامج التأهيل والإصابات الرياضية",
                p =>
                    p.Resource.Contains("health", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "staff-members" && p.Action == "view")
                    || (p.Resource == "person-profiles" && p.Action == "view")
            ),
            (
                "REHAB_SPEC",
                "Sports Rehabilitation Specialist",
                "أخصائي التأهيل الحركي والبدني",
                "Conducts injury rehabilitation sessions and mobility screening",
                "جلسات التأهيل الحركي والبدني بعد الإصابات الرياضية",
                p =>
                    p.Resource.Contains("health", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "person-profiles" && p.Action == "view")
            ),
            (
                "NUTRITIONIST",
                "Sports Nutrition & Wellness Advisor",
                "أخصائي التغذية الرياضية والصحة",
                "Designs nutritional plans and monitors athletic body composition",
                "إعداد الخطط الغذائية ومتابعة القياسات البدنية للاعبين",
                p =>
                    p.Resource.Contains("health", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "person-profiles" && p.Action == "view")
            ),
            (
                "SPORTS_PSYCH",
                "High Performance Mental Coach",
                "أخصائي الإعداد النفسي الرياضي",
                "Provides mental performance preparation, focus drills, and pressure management",
                "جلسات الإعداد النفسي ومهارات التركيز والتعامل مع ضغوط المباريات",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "person-profiles" && p.Action == "view")
            ),
            (
                "RECOVERY_SPEC",
                "Hydro & Cryotherapy Specialist",
                "أخصائي الاستشفاء والساونا والجاكوزي",
                "Manages ice baths, hydro-recovery pools, and athlete post-match recovery",
                "إدارة أحواض الاستشفاء والجاكوزي وغرف الساونا ومسارات التعافي العضلي",
                p =>
                    p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "reservations" && p.Action == "view")
            ),
            (
                "DOPING_LIAISON",
                "Anti-Doping & Medical Compliance Officer",
                "مسؤول الامتثال الطبي ومكافحة المنشطات",
                "Ensures compliance with national sports anti-doping regulations and health filings",
                "متابعة معايير المنظمة الوطنية لمكافحة المنشطات والاشتراطات الصحية الرسمية",
                p =>
                    p.Resource.Contains("compliance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("audit", StringComparison.OrdinalIgnoreCase)
            ),
        ];
}
