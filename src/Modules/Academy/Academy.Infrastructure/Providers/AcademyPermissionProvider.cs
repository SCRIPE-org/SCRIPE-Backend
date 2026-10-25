using Core.Application.Abstractions.Seeding;

namespace Academy.Infrastructure.Providers;

/// <summary>
/// Sovereign permission provider for the Academy module.
/// All permissions declare RequiredModule = "Academy" and RequiredFeature = "Academy.Enabled".
/// Guarantees exact PBAC alignment with SCRIPE Entitlements and frontend gates.
/// </summary>
public sealed class AcademyPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Academy";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            // ── Command Center & Overview ──
            new(
                Resource: "academy-overview",
                Action: "view",
                DescriptionEn: "Access the Academy command center, operational health, and exception queues.",
                DescriptionAr: "الوصول إلى لوحة التحكم الرئيسية للأكاديمية وحالة التشغيل وطوابير الاستثناءات.",
                NameEn: "View Academy Overview",
                NameAr: "عرض لوحة الأكاديمية",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),

            // ── Programs ──
            new(
                Resource: "academy-programs",
                Action: "view",
                DescriptionEn: "View academy programs, age brackets, and level criteria.",
                DescriptionAr: "عرض برامج الأكاديمية والفئات العمرية ومعايير المستويات.",
                NameEn: "View Programs",
                NameAr: "عرض البرامج",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-programs",
                Action: "create",
                DescriptionEn: "Create new academy training programs.",
                DescriptionAr: "إنشاء برامج تدريبية جديدة في الأكاديمية.",
                NameEn: "Create Program",
                NameAr: "إنشاء برنامج",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-programs",
                Action: "update",
                DescriptionEn: "Update academy program details, curriculum, and policies.",
                DescriptionAr: "تحديث تفاصيل برنامج الأكاديمية والمنهج والسياسات.",
                NameEn: "Update Program",
                NameAr: "تحديث البرنامج",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-programs",
                Action: "delete",
                DescriptionEn: "Archive or delete an academy program.",
                DescriptionAr: "أرشفة أو حذف برنامج أكاديمية.",
                NameEn: "Delete Program",
                NameAr: "حذف البرنامج",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),

            // ── Program Offerings ──
            new(
                Resource: "academy-offerings",
                Action: "view",
                DescriptionEn: "View program offerings, schedules, branch delivery, and capacity.",
                DescriptionAr: "عرض العروض التدريبية ومواعيد الفروع والسعة الاستيعابية.",
                NameEn: "View Offerings",
                NameAr: "عرض العروض",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-offerings",
                Action: "create",
                DescriptionEn: "Create a seasonal or term-based program offering.",
                DescriptionAr: "إنشاء عرض تدريبي موسمي أو فصلي.",
                NameEn: "Create Offering",
                NameAr: "إنشاء عرض",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-offerings",
                Action: "update",
                DescriptionEn: "Modify offering capacity, schedule parameters, or branch assignment.",
                DescriptionAr: "تعديل سعة العرض ومواعيده وفرعه.",
                NameEn: "Update Offering",
                NameAr: "تحديث العرض",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-offerings",
                Action: "delete",
                DescriptionEn: "Cancel or decommission an offering.",
                DescriptionAr: "إلغاء أو إيقاف عرض تدريبي.",
                NameEn: "Delete Offering",
                NameAr: "حذف العرض",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),

            // ── Trials ──
            new(
                Resource: "academy-trials",
                Action: "view",
                DescriptionEn: "View trial bookings, applicant history, and evaluation outcomes.",
                DescriptionAr: "عرض حجوزات الفترات التجريبية وتاريخ المتقدمين ونتائج التقييم.",
                NameEn: "View Trials",
                NameAr: "عرض التجارب",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-trials",
                Action: "create",
                DescriptionEn: "Schedule an athlete trial session.",
                DescriptionAr: "جدولة حصة تجريبية لرياضي.",
                NameEn: "Schedule Trial",
                NameAr: "جدولة تجربة",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-trials",
                Action: "update",
                DescriptionEn: "Update trial schedule, attendance, or notes.",
                DescriptionAr: "تحديث موعد التجربة أو الحضور أو الملاحظات.",
                NameEn: "Update Trial",
                NameAr: "تحديث التجربة",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-trials",
                Action: "review",
                DescriptionEn: "Submit technical coach evaluation and admission decision for a trial.",
                DescriptionAr: "تسجيل التقييم الفني للمدرب وقرار القبول للتجربة.",
                NameEn: "Review Trial",
                NameAr: "تقييم التجربة",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-trials",
                Action: "delete",
                DescriptionEn: "Cancel or withdraw a trial registration.",
                DescriptionAr: "إلغاء أو سحب تسجيل تجربة.",
                NameEn: "Cancel Trial",
                NameAr: "إلغاء التجربة",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),

            // ── Enrollments ──
            new(
                Resource: "academy-enrollments",
                Action: "view",
                DescriptionEn: "View active, paused, and completed athlete enrollments.",
                DescriptionAr: "عرض تسجيلات الرياضيين النشطة والمعلقة والمكتملة.",
                NameEn: "View Enrollments",
                NameAr: "عرض التسجيلات",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-enrollments",
                Action: "create",
                DescriptionEn: "Enroll an athlete into a program offering and initiate commercial quote.",
                DescriptionAr: "تسجيل رياضي في عرض تدريبي وطلب تسعيرة الاشتراك.",
                NameEn: "Create Enrollment",
                NameAr: "إنشاء تسجيل",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-enrollments",
                Action: "update",
                DescriptionEn: "Modify enrollment status, pause, resume, or adjust operational dates.",
                DescriptionAr: "تعديل حالة التسجيل أو التجميد أو الاستئناف أو التواريخ.",
                NameEn: "Update Enrollment",
                NameAr: "تعديل التسجيل",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-enrollments",
                Action: "cancel",
                DescriptionEn: "Cancel or withdraw an athlete enrollment.",
                DescriptionAr: "إلغاء أو سحب تسجيل رياضي.",
                NameEn: "Cancel Enrollment",
                NameAr: "إلغاء التسجيل",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-enrollments",
                Action: "transfer",
                DescriptionEn: "Transfer an enrolled athlete between groups or offerings with audit history.",
                DescriptionAr: "نقل رياضي مسجل بين المجموعات أو العروض مع حفظ السجل.",
                NameEn: "Transfer Enrollment",
                NameAr: "نقل التسجيل",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),

            // ── Training Groups ──
            new(
                Resource: "academy-groups",
                Action: "view",
                DescriptionEn: "View training groups, cohort rosters, and assigned coaches.",
                DescriptionAr: "عرض مجموعات التدريب وقوائم اللاعبين والمدربين المعينين.",
                NameEn: "View Groups",
                NameAr: "عرض المجموعات",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-groups",
                Action: "create",
                DescriptionEn: "Create a training group with age, level, and capacity constraints.",
                DescriptionAr: "إنشاء مجموعة تدريبية مع قيود العمر والمستوى والسعة.",
                NameEn: "Create Group",
                NameAr: "إنشاء مجموعة",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-groups",
                Action: "update",
                DescriptionEn: "Modify group capacity, assigned coach, or schedule binding.",
                DescriptionAr: "تعديل سعة المجموعة أو المدرب المعين أو مواعيدها.",
                NameEn: "Update Group",
                NameAr: "تحديث المجموعة",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-groups",
                Action: "delete",
                DescriptionEn: "Disband or archive a training group.",
                DescriptionAr: "حل أو أرشفة مجموعة تدريبية.",
                NameEn: "Delete Group",
                NameAr: "حذف المجموعة",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),

            // ── Training Sessions ──
            new(
                Resource: "academy-sessions",
                Action: "view",
                DescriptionEn: "View scheduled training sessions, venues, and assigned coaches.",
                DescriptionAr: "عرض الحصص التدريبية المجدولة والأماكن والمدربين.",
                NameEn: "View Sessions",
                NameAr: "عرض الحصص",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-sessions",
                Action: "create",
                DescriptionEn: "Schedule training sessions for a training group.",
                DescriptionAr: "جدولة حصص تدريبية لمجموعة تدريب.",
                NameEn: "Schedule Session",
                NameAr: "جدولة حصة",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-sessions",
                Action: "update",
                DescriptionEn: "Modify session time, assign substitute coach, or update location.",
                DescriptionAr: "تعديل وقت الحصة أو تعيين مدرب بديل أو تعديل الموقع.",
                NameEn: "Update Session",
                NameAr: "تعديل الحصة",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-sessions",
                Action: "delete",
                DescriptionEn: "Cancel a training session.",
                DescriptionAr: "إلغاء حصة تدريبية.",
                NameEn: "Cancel Session",
                NameAr: "إلغاء الحصة",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),

            // ── Attendance ──
            new(
                Resource: "academy-attendance",
                Action: "view",
                DescriptionEn: "View attendance records, presence rates, and absence reasons.",
                DescriptionAr: "عرض سجلات الحضور ونسب الحضور وأسباب الغياب.",
                NameEn: "View Attendance",
                NameAr: "عرض الحضور",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-attendance",
                Action: "record",
                DescriptionEn: "Record athlete attendance for an assigned session.",
                DescriptionAr: "تسجيل حضور الرياضيين في الحصة المعينة.",
                NameEn: "Record Attendance",
                NameAr: "تسجيل الحضور",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-attendance",
                Action: "correct",
                DescriptionEn: "Submit an audited correction to past attendance records.",
                DescriptionAr: "تقديم تصحيح مدقق لسجل حضور سابق.",
                NameEn: "Correct Attendance",
                NameAr: "تصحيح الحضور",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),

            // ── External Locations ──
            new(
                Resource: "academy-locations",
                Action: "view",
                DescriptionEn: "View external training facilities and non-venue pitch locations.",
                DescriptionAr: "عرض مواقع التدريب الخارجية والملاعب غير التابعة للمنشأة.",
                NameEn: "View Locations",
                NameAr: "عرض المواقع",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-locations",
                Action: "create",
                DescriptionEn: "Add an external pitch or training site reference.",
                DescriptionAr: "إضافة موقع ملعب أو تدريب خارجي.",
                NameEn: "Add Location",
                NameAr: "إضافة موقع",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-locations",
                Action: "update",
                DescriptionEn: "Update external training location details and site contacts.",
                DescriptionAr: "تحديث بيانات الموقع الخارجي ومسؤولي الاتصال.",
                NameEn: "Update Location",
                NameAr: "تحديث الموقع",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-locations",
                Action: "delete",
                DescriptionEn: "Remove an external training location reference.",
                DescriptionAr: "حذف مرجع موقع تدريب خارجي.",
                NameEn: "Delete Location",
                NameAr: "حذف الموقع",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),

            // ── Assessments ──
            new(
                Resource: "academy-assessments",
                Action: "view",
                DescriptionEn: "View sport-neutral athlete developmental assessments and benchmarks.",
                DescriptionAr: "عرض التقييمات التطورية الرياضية المحايدة ومؤشرات الأداء.",
                NameEn: "View Assessments",
                NameAr: "عرض التقييمات",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-assessments",
                Action: "record",
                DescriptionEn: "Record athlete skill progress and benchmark metrics.",
                DescriptionAr: "تسجيل تقدم مهارات الرياضي ومؤشرات القياس.",
                NameEn: "Record Assessment",
                NameAr: "تسجيل تقييم",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
            new(
                Resource: "academy-assessments",
                Action: "update",
                DescriptionEn: "Update or calibrate benchmark evaluation criteria.",
                DescriptionAr: "تحديث أو معايرة معايير التقييم المرجعية.",
                NameEn: "Update Assessment",
                NameAr: "تحديث التقييم",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: new[] { "TENANT_ADMIN" }
            ),
        }.AsReadOnly();
}
