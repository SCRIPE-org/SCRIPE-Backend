using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Operations and coaching departmental role template definitions for development seeding.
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
    )> GetOpsAndCoachingRoleTemplates() =>
        [
            // Operations & Scheduling
            (
                "BOOKING",
                "Booking Coordinator",
                "منسق الحجوزات والملاعب",
                "Schedules facilities, manages booking lifecycle, and views contact directory",
                "تنسيق الملاعب والحجوزات وإدارة الجداول ودليل الاتصال",
                p =>
                    (
                        (
                            p.Resource.Contains("venue", StringComparison.OrdinalIgnoreCase)
                            || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                            || p.Resource.Contains(
                                "reservation",
                                StringComparison.OrdinalIgnoreCase
                            )
                            || p.Resource.Contains("schedul", StringComparison.OrdinalIgnoreCase)
                            || p.Resource.Contains("booking", StringComparison.OrdinalIgnoreCase)
                        ) && !p.Action.Equals("delete", StringComparison.OrdinalIgnoreCase)
                    )
                    || (
                        (
                            p.Resource == "contacts"
                            || p.Resource == "contact-points"
                            || p.Resource == "person-profiles"
                            || p.Resource == "organization-profiles"
                        ) && (p.Action == "view" || p.Action == "create" || p.Action == "update")
                    )
            ),
            (
                "PITCH_MGR",
                "Pitch & Grounds Supervisor",
                "مشرف الملاعب والعشب الرياضي",
                "Supervises pitch readiness, line marking, turf inspections, and operational blackouts",
                "الإشراف على جاهزية الملاعب وتخطيط الخطوط وفحص العشب وتعيين فترات الصيانة",
                p =>
                    p.Resource.Contains("venue", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("maintenance", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("blackout", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("schedul", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "SCHEDULER",
                "Master Schedule Planner",
                "مخطط الجداول التشغيلية المعتمد",
                "Plans facility schedule allocations, holiday windows, and seasonal tournament slots",
                "تخطيط تخصيصات الملاعب وفترات العطلات ومواعيد البطولات الموسمية",
                p =>
                    p.Resource.Contains("schedul", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("availability", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("calendar", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "EQUIP_MGR",
                "Equipment Steward & Kit Manager",
                "مسؤول العهدة والمعدات الرياضية",
                "Tracks sports gear inventory, match balls, nets, and maintenance work orders",
                "تتبع مخزون المعدات والكرات وشباك الملاعب وأوامر عمل الصيانة",
                p =>
                    p.Resource.Contains("work-items", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("assets", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("inventory", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("facilities", StringComparison.OrdinalIgnoreCase)
            ),
            (
                "REFEREE_COORD",
                "Match Officials & Referee Coordinator",
                "منسق الحكام والمسؤولين الفنيين",
                "Assigns certified referees, pitch marshals, and timekeepers to tournament fixtures",
                "تعيين الحكام المعتمدين ومراقبي المباريات والميقاتيين لمباريات البطولات",
                p =>
                    p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "staff-members" && p.Action == "view")
                    || (p.Resource == "person-profiles" && p.Action == "view")
            ),
            (
                "TOURNAMENT_DIR",
                "Tournament & Competition Director",
                "مدير البطولات والمسابقات الرياضية",
                "Manages championship draw brackets, league fixtures, and facility reservations",
                "إدارة جداول ومجموعات البطولات ومباريات الدوري وتخصيص الملاعب للفعاليات",
                p =>
                    p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("venue", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("calendar", StringComparison.OrdinalIgnoreCase)
            ),
            // Coaching & Academy
            (
                "HEAD_COACH",
                "Academy Head Coach & Technical Director",
                "المدير الفني ومدرب الأكاديمية",
                "Evaluates player competencies, manages guardian contacts, and checks training pitch availability",
                "تقييم المهارات الفنية للاعبين والاطلاع على بيانات أولياء الأمور وجداول تدريب الملاعب",
                p =>
                    (p.Resource == "staff-members" && p.Action == "view")
                    || p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("availability", StringComparison.OrdinalIgnoreCase)
                    || (
                        (p.Resource == "contacts" || p.Resource == "person-profiles")
                        && (p.Action == "view" || p.Action == "update")
                    )
                    || p.Resource.Contains("relationship", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "venue-dashboard" && p.Action == "view")
                    || (p.Resource == "facilities" && p.Action == "view")
                    || (p.Resource == "reservations" && p.Action == "view")
            ),
            (
                "YOUTH_COACH",
                "Youth Academy Development Coach",
                "مدرب الفئات السنية والناشئين",
                "Conducts technical training drills, tracks youth skill progress, and liaises with parents",
                "تنفيذ تدريبات الناشئين وتتبع التطور المهاري والتواصل مع أولياء الأمور",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("relationship", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "person-profiles" && p.Action == "view")
                    || (p.Resource == "reservations" && p.Action == "view")
            ),
            (
                "FITNESS_COACH",
                "Strength & Conditioning Coach",
                "مدرب الإعداد البدني والأحمال",
                "Designs conditioning workouts, manages fitness gym areas, and oversees physical readiness",
                "تصميم برامج اللياقة البدنية وإدارة صالات الإعداد البدني ومتابعة الجاهزية",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("availability", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            (
                "GOALKEEPER_COACH",
                "Goalkeeping Specialist Trainer",
                "مدرب حراس المرمى التخصصي",
                "Trains goalkeepers and evaluates specialized goalkeeping metrics",
                "تدريب حراس المرمى وتقييم المهارات التخصصية للحراسة",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "reservations" && p.Action == "view")
            ),
            (
                "PADEL_COACH",
                "Head Padel Professional",
                "كبير مدربي أكاديمية البادل",
                "Conducts padel coaching clinics, ratings assessments, and court clinic schedules",
                "تنظيم برامج تدريب البادل وتقييم المستويات وجداول التدريب في الملاعب",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            (
                "TENNIS_PRO",
                "Head Tennis Professional",
                "مدير أكاديمية التنس الأرضي",
                "Directs tennis coaching curriculum, junior squads, and private court lessons",
                "إدارة مناهج تدريب التنس والفرق العمرية والحصص التدريبية الخاصة",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            (
                "SWIM_HEAD_COACH",
                "Aquatics Head Coach & Master Trainer",
                "كبير مدربي السباحة والألعاب المائية",
                "Plans squad lane allocations, swim stroke evaluations, and competition entries",
                "تخطيط مسارات تدريب السباحة وتقييم الأداء والمشاركة في بطولات السباحة",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
            (
                "SQUASH_PRO",
                "Squash Technical Director",
                "المدير الفني لأكاديمية الإسكواش",
                "Coordinates exhibition glass court clinics and competitive squash ladders",
                "تنظيم تدريبات الإسكواش بالملعب الزجاجي وجداول دوريات التحدي",
                p =>
                    p.Resource.Contains("competenc", StringComparison.OrdinalIgnoreCase)
                    || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                    || (p.Resource == "facilities" && p.Action == "view")
            ),
        ];
}
