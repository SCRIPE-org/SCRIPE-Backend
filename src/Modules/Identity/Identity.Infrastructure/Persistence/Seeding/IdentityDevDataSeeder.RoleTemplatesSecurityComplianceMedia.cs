using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Security, compliance, and media departmental role template definitions for development seeding.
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
    )> GetSecurityComplianceMediaRoleTemplates() =>
        [
            // Security & Site Operations
            (
                "SECURITY_CHIEF",
                "Campus Security & Surveillance Chief",
                "مدير الأمن والحراسة والمراقبة بالكاميرات",
                "Oversees perimeter guards, CCTV monitoring, and emergency procedures",
                "الإشراف على بوابات المجمع ومنظومة كاميرات المراقبة وخطط الطوارئ",
                p =>
                    p.Resource.Contains("security", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            (
                "ACCESS_CONTROL",
                "Smart Badge & Turnstiles Specialist",
                "أخصائي البوابات الإلكترونية والبطاقات الذكية",
                "Manages automated turnstiles, RFID membership wristbands, and gate privileges",
                "برمجة بوابات الدخول الإلكترونية وأساور العضويات المشفرة وصلاحيات الدخول",
                p =>
                    p.Resource.Contains("contacts", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            (
                "PARKING_MGR",
                "VIP & Facility Parking Operations Lead",
                "مشرف المواقف وخدمات ركن السيارات",
                "Directs spectator traffic flow, VIP reserved bays, and team bus access",
                "تنظيم حركة المركبات وحجوزات مواقف كبار الزوار وحافلات الفرق الرياضية",
                p =>
                    (p.Resource == "facilities" || p.Resource == "reservations")
                    && p.Action == "view"
            ),
            // Compliance, Legal & Audit
            (
                "DPO",
                "Data Protection & Privacy Officer",
                "مسؤول حماية البيانات والخصوصية",
                "Audits consent records, retention schedules, and subject access requests",
                "متابعة سجلات الموافقة وسياسات الاستبقاء وسجلات الخصوصية",
                p =>
                    p.Resource.StartsWith("compliance_", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("audit", StringComparison.OrdinalIgnoreCase)
                    || (
                        (p.Resource == "contacts" || p.Resource == "contact-points")
                        && p.Action == "view"
                    )
            ),
            (
                "LEGAL_COUNSEL",
                "Sports Legal & Contract Officer",
                "المستشار القانوني والعقود الرياضية",
                "Reviews athlete agreements, sponsorship deals, and academy liability waivers",
                "مراجعة عقود اللاعبين واتفاقيات الرعاية وإقرارات المسؤولية",
                p =>
                    p.Resource.Contains("compliance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("contract", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("regulation", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "contacts" && p.Action == "view")
            ),
            (
                "REGULATION_AUDITOR",
                "League Compliance & Regulatory Auditor",
                "مدقق اللوائح والاشتراطات الرسمية",
                "Audits facility licensing, sports federation compliance, and match certifications",
                "تدقيق تراخيص المنشآت والامتثال لمتطلبات الاتحادات الرياضية",
                p =>
                    p.Resource.Contains("compliance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("audit", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("policy", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "OPERATIONS_AUDITOR",
                "Internal Operations & Quality Auditor",
                "مدقق الجودة والعمليات الداخلية",
                "Conducts operational compliance audits across facility hygiene and customer service",
                "مراجعة جودة العمليات التشغيلية ومعايير النظافة والخدمة المقدمة للأعضاء",
                p =>
                    p.Resource.Contains("audit", StringComparison.OrdinalIgnoreCase)
                    || (
                        (p.Resource == "facilities" || p.Resource == "reservations")
                        && p.Action == "view"
                    )
            ),
            // Analytics, Marketing & Media
            (
                "SPORTS_ANALYST",
                "Performance & Video Analyst",
                "محلل الأداء الفني والبيانات الرياضية",
                "Analyzes match statistics, facility utilization heatmaps, and athlete KPIs",
                "تحليل إحصائيات المباريات ومعدلات إشغال الملاعب ومؤشرات الأداء",
                p =>
                    p.Resource.Contains("analytics", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("dashboard", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "reservations" && p.Action == "view")
            ),
            (
                "MARKETING_LEAD",
                "Community Outreach & Marketing Lead",
                "مسؤول التسويق والمبادرات المجتمعية",
                "Coordinates tournament branding, public open days, and community sports programs",
                "تنظيم حملات تسويق البطولات والأيام الرياضية المفتوحة والفعاليات",
                p =>
                    p.Resource.Contains("communication", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("campaign", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("marketplace", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "contacts" && p.Action == "view")
            ),
            (
                "BROADCAST_LEAD",
                "Match Streaming & Video Production Lead",
                "مسؤول البث المباشر والإنتاج الإعلامي",
                "Operates live pitch cameras, scoreboard streaming, and tactical recording",
                "تشغيل كاميرات البث بالملاعب والشاشات الإلكترونية والتسجيل التكتيكي",
                p =>
                    p.Resource.Contains("media", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            (
                "DIGITAL_COMM",
                "Digital Communications & Push Alerts Lead",
                "أخصائي الإعلام الرقمي والإشعارات الفورية",
                "Publishes mobile app broadcasts, SMS alerts, and tournament schedule changes",
                "إرسال الإشعارات الفورية للأعضاء ورسائل الجوال بالتحديثات والتعديلات",
                p =>
                    p.Resource.Contains("communication", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "contacts" && p.Action == "view")
            ),
            (
                "SPONSOR_EXEC",
                "Commercial Partnerships & Sponsorship Executive",
                "مسؤول الرعايات والشراكات التجارية",
                "Manages pitch-side advertising boards, sponsor activations, and club corporate relations",
                "إدارة لوحات الإعلانات بالملاعب وعقود الرعاية والشركاء التجاريين",
                p =>
                    (
                        p.Resource == "organization-profiles"
                        || p.Resource == "contacts"
                        || p.Resource == "facilities"
                    )
                    && p.Action == "view"
            ),
            (
                "EVENT_COORD",
                "Matchday Hospitality & Events Planner",
                "منسق الفعاليات والمناسبات الخاصة",
                "Plans private pitch bookings, corporate sports days, and trophy celebrations",
                "تنسيق الفعاليات الرياضية للشركات وحفلات التتويج والمناسبات الخاصة بالمجمع",
                p =>
                    p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
        ];
}
