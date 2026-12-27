using CRM.Domain.Entities;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Deal workflow seed catalog builders for <see cref="CrmPipelineSeedCatalog"/>.
/// </summary>
public static partial class CrmPipelineSeedCatalog
{
    /// <summary>
    /// Builds the canonical Deal and Lead workflow catalog for a tenant.
    /// </summary>
    public static IReadOnlyList<CrmPipeline> BuildSeedWorkflowCatalog(Guid? tenantId = null)
    {
        var list = new List<CrmPipeline>();
        list.AddRange(BuildDealWorkflowCatalog(tenantId));
        list.AddRange(BuildLeadWorkflowCatalog(tenantId));
        return list;
    }

    private static IReadOnlyList<CrmPipeline> BuildDealWorkflowCatalog(Guid? tenantId) =>
        new List<CrmPipeline>
        {
            CreateSeed(
                tenantId,
                "deal.fast_track",
                "deal",
                false,
                "2-Stage Fast-Track Deal Flow",
                "مسار الصفقات السريع (مرحلتان)",
                new (string, int, string, string, int, string, bool, string?)[]
                {
                    (
                        "default.discovery",
                        1,
                        "Pitch & Qualification",
                        "العرض والتأهيل",
                        35,
                        "todo",
                        false,
                        "[\"estimatedAmount\"]"
                    ),
                    (
                        "default.proposal",
                        2,
                        "Contract Closing",
                        "إغلاق العقد",
                        85,
                        "in_progress",
                        false,
                        "[\"canonicalContactId\",\"targetCloseDate\"]"
                    ),
                },
                new[]
                {
                    (
                        "default.discovery",
                        "default.proposal",
                        "forward",
                        "Advance to Closing",
                        "الانتقال للإغلاق"
                    ),
                    (
                        "default.proposal",
                        "default.discovery",
                        "backward",
                        "Return to Pitch",
                        "إرجاع للعرض"
                    ),
                }
            ),
            CreateSeed(
                tenantId,
                "deal.sports_sponsorship",
                "deal",
                false,
                "Sports Brand Sponsorship & Naming Rights",
                "مسار الرعايات الرياضية وحقوق التسمية",
                new[]
                {
                    (
                        "default.discovery",
                        1,
                        "Rights Inventory Match",
                        "مطابقة أصول الرعاية",
                        15,
                        "todo",
                        false,
                        (string?)null
                    ),
                    (
                        "default.qualification",
                        2,
                        "Brand Deck & Valuation",
                        "تقديم ملف الرعاية والتقييم",
                        45,
                        "in_progress",
                        false,
                        "[\"estimatedAmount\"]"
                    ),
                    (
                        "default.proposal",
                        3,
                        "Category Exclusivity & Legal",
                        "الحصرية والمراجعة القانونية",
                        75,
                        "in_progress",
                        false,
                        "[\"canonicalContactId\",\"estimatedAmount\"]"
                    ),
                    (
                        "default.negotiation",
                        4,
                        "Board Sign-Off & Activation",
                        "اعتماد مجلس الإدارة والتفعيل",
                        95,
                        "in_progress",
                        false,
                        "[\"canonicalContactId\",\"targetCloseDate\"]"
                    ),
                },
                new[]
                {
                    (
                        "default.discovery",
                        "default.qualification",
                        "forward",
                        "Present Sponsorship Deck",
                        "تقديم عرض الرعاية"
                    ),
                    (
                        "default.qualification",
                        "default.proposal",
                        "forward",
                        "Submit Term Sheet",
                        "تقديم مسودة الشروط"
                    ),
                    (
                        "default.proposal",
                        "default.negotiation",
                        "forward",
                        "Send to Board Approval",
                        "إرسال لاعتماد المجلس"
                    ),
                    (
                        "default.negotiation",
                        "default.proposal",
                        "backward",
                        "Revise Exclusivity Terms",
                        "تعديل شروط الحصرية"
                    ),
                }
            ),
            CreateSeed(
                tenantId,
                "deal.academy_enrollment",
                "deal",
                false,
                "Academy Seasonal Enrollment & Athlete Intake",
                "مسار تسجيل الأكاديمية وتجارب الأداء",
                new[]
                {
                    (
                        "default.discovery",
                        1,
                        "Athlete Inquiry & Age Group",
                        "استفسار اللاعب والفئة العمرية",
                        20,
                        "todo",
                        false,
                        (string?)null
                    ),
                    (
                        "default.qualification",
                        2,
                        "Pitch Trial & Coach Evaluation",
                        "تجربة الأداء وتقييم المدرب",
                        50,
                        "in_progress",
                        false,
                        (string?)null
                    ),
                    (
                        "default.solution_fit",
                        3,
                        "Medical Clearance & Roster Fit",
                        "الفحص الطبي وتوافر القائمة",
                        75,
                        "in_progress",
                        false,
                        "[\"solutionFitConfirmed\"]"
                    ),
                    (
                        "default.proposal",
                        4,
                        "Tuition Package & Guardian Sign-Off",
                        "باقة الرسوم وموافقة ولي الأمر",
                        92,
                        "in_progress",
                        false,
                        "[\"canonicalContactId\",\"estimatedAmount\"]"
                    ),
                },
                new[]
                {
                    (
                        "default.discovery",
                        "default.qualification",
                        "forward",
                        "Schedule Pitch Trial",
                        "جدولة تجربة الأداء"
                    ),
                    (
                        "default.qualification",
                        "default.solution_fit",
                        "forward",
                        "Pass Coach Evaluation",
                        "اجتياز تقييم المدرب"
                    ),
                    (
                        "default.solution_fit",
                        "default.proposal",
                        "forward",
                        "Issue Tuition Offer",
                        "إصدار عرض الرسوم"
                    ),
                    (
                        "default.proposal",
                        "default.solution_fit",
                        "backward",
                        "Request Scholarship Review",
                        "طلب مراجعة المنحة"
                    ),
                }
            ),
            CreateSeed(
                tenantId,
                "deal.venue_block_booking",
                "deal",
                false,
                "Corporate Venue & Stadium Block Booking",
                "مسار حجوزات الملاعب والفعاليات الكبرى",
                new[]
                {
                    (
                        "default.discovery",
                        1,
                        "Topology & Slot Check",
                        "فحص توافر الملاعب",
                        25,
                        "todo",
                        false,
                        (string?)null
                    ),
                    (
                        "default.proposal",
                        2,
                        "Deposit & Catering Quote",
                        "عرض السعر والتأمين",
                        65,
                        "in_progress",
                        false,
                        "[\"canonicalContactId\",\"estimatedAmount\"]"
                    ),
                    (
                        "default.negotiation",
                        3,
                        "Contract & Pitch Lock",
                        "تأكيد العقد وحجز الملعب",
                        90,
                        "in_progress",
                        false,
                        "[\"canonicalContactId\",\"targetCloseDate\"]"
                    ),
                },
                new[]
                {
                    (
                        "default.discovery",
                        "default.proposal",
                        "forward",
                        "Issue Venue Quote",
                        "إصدار عرض حجز المنشأة"
                    ),
                    (
                        "default.proposal",
                        "default.negotiation",
                        "forward",
                        "Confirm Deposit & Lock Pitch",
                        "تأكيد الدفعة وحجز الملعب"
                    ),
                    (
                        "default.negotiation",
                        "default.proposal",
                        "backward",
                        "Adjust Booking Dates",
                        "تعديل مواعيد الحجز"
                    ),
                }
            ),
        };
}
