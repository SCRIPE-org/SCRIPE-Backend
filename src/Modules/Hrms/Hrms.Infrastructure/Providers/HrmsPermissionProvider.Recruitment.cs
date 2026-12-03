using Core.Application.Abstractions.Seeding;

namespace Hrms.Infrastructure.Providers;

public sealed partial class HrmsPermissionProvider : IModulePermissionProvider
{
    private static IEnumerable<PermissionDefinition> GetRecruitmentPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Candidates ──
            new(
                Resource: "candidates",
                Action: "view",
                DescriptionEn: "View recruitment candidates, profiles, documents, and timeline history.",
                DescriptionAr: "عرض المرشحين للتوظيف وملفاتهم ومستنداتهم وسجل المتابعة.",
                NameEn: "View Candidates",
                NameAr: "عرض المرشحين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "candidates",
                Action: "create",
                DescriptionEn: "Create new recruitment candidate profiles.",
                DescriptionAr: "إنشاء ملفات مرشحين جدد للتوظيف.",
                NameEn: "Create Candidates",
                NameAr: "إضافة مرشحين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "candidates",
                Action: "update",
                DescriptionEn: "Update candidate profiles, pipeline status, and attachments.",
                DescriptionAr: "تحديث بيانات المرشحين ومراحل التوظيف والمرفقات.",
                NameEn: "Update Candidates",
                NameAr: "تعديل المرشحين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "candidates",
                Action: "delete",
                DescriptionEn: "Soft-delete unconverted candidate profiles.",
                DescriptionAr: "حذف ملفات المرشحين غير المحولين إلى موظفين (حذف مؤقت).",
                NameEn: "Delete Candidates",
                NameAr: "حذف المرشحين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "candidates",
                Action: "convert",
                DescriptionEn: "Convert accepted candidates into official employee profiles.",
                DescriptionAr: "تحويل المرشحين المقبولين إلى ملفات موظفين رسمية.",
                NameEn: "Convert Candidates to Employees",
                NameAr: "تحويل المرشحين إلى موظفين",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),

            // ── Interviews ──
            new(
                Resource: "interviews",
                Action: "view",
                DescriptionEn: "View candidate interview schedules and evaluation summaries.",
                DescriptionAr: "عرض جداول مقابلات المرشحين وملخصات التقييم.",
                NameEn: "View Interviews",
                NameAr: "عرض المقابلات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
            new(
                Resource: "interviews",
                Action: "manage",
                DescriptionEn: "Schedule, reschedule, cancel, and evaluate candidate interviews.",
                DescriptionAr: "جدولة وإعادة جدولة وإلغاء وتقييم مقابلات المرشحين.",
                NameEn: "Manage Interviews",
                NameAr: "إدارة المقابلات",
                Category: "HRMS Management",
                RequiredModule: "Hrms",
                RequiredFeature: "Hrms.Enabled"
            ),
        };
}
