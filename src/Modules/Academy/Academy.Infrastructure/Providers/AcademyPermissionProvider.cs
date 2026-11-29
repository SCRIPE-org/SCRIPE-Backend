using Core.Application.Abstractions.Seeding;
using Academy.Application.Security;

namespace Academy.Infrastructure.Providers;

/// <summary>
/// Sovereign permission provider for the Academy module.
/// All permissions declare RequiredModule = "Academy" and RequiredFeature = "Academy.Enabled".
/// Default roles are mapped accurately according to the 8 standard business personas
/// defined in AcademyRoleTemplateCatalog.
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
                DefaultRoles: GetRolesForPermission("academy-overview.view")
            ),

            // ── Safeguarding & Child Protection ──
            new(
                Resource: "academy-safeguarding",
                Action: "view",
                DescriptionEn: "Access sensitive youth safeguarding data, medical notes, and emergency contact details.",
                DescriptionAr: "الوصول إلى بيانات حماية الطفل وسجلات الملاحظات الطبية وجهات اتصال الطوارئ.",
                NameEn: "View Youth Safeguarding Alerts",
                NameAr: "عرض تنبيهات حماية الطفل",
                Category: "Youth Protection",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-safeguarding.view")
            ),

            // ── Athletes & Intake ──
            new(
                Resource: "academy-athletes",
                Action: "view",
                DescriptionEn: "View academy athletes, demographics, and multi-sport profiles under safeguarding rules.",
                DescriptionAr: "عرض سجلات الرياضيين والملفات الشخصية وتتبع الرياضات المتعددة وفق ضوابط الحماية.",
                NameEn: "View Athletes",
                NameAr: "عرض الرياضيين",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-athletes.view")
            ),
            new(
                Resource: "academy-athletes",
                Action: "create",
                DescriptionEn: "Register new child or adult athletes, link siblings, and capture intake consents.",
                DescriptionAr: "تسجيل رياضيين جدد أطفال أو بالغين، وربط الأخوة، وتوثيق موافقات القبول.",
                NameEn: "Register Athlete",
                NameAr: "تسجيل رياضي",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-athletes.create")
            ),
            new(
                Resource: "academy-athletes",
                Action: "update",
                DescriptionEn: "Update athlete details, contact information, and add sport participations.",
                DescriptionAr: "تحديث بيانات الرياضي وجهات الاتصال وإضافة مشاركات رياضية.",
                NameEn: "Update Athlete",
                NameAr: "تحديث بيانات الرياضي",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-athletes.update")
            ),
            new(
                Resource: "academy-athletes",
                Action: "delete",
                DescriptionEn: "Archive or deactivate athlete records.",
                DescriptionAr: "أرشفة أو إلغاء تفعيل سجلات الرياضيين.",
                NameEn: "Delete Athlete",
                NameAr: "حذف أو أرشفة رياضي",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-athletes.delete")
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
                DefaultRoles: GetRolesForPermission("academy-programs.view")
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
                DefaultRoles: GetRolesForPermission("academy-programs.create")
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
                DefaultRoles: GetRolesForPermission("academy-programs.update")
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
                DefaultRoles: GetRolesForPermission("academy-programs.delete")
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
                DefaultRoles: GetRolesForPermission("academy-offerings.view")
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
                DefaultRoles: GetRolesForPermission("academy-offerings.create")
            ),
            new(
                Resource: "academy-offerings",
                Action: "update",
                DescriptionEn: "Update program offering details, term schedules, or capacity limits.",
                DescriptionAr: "تحديث تفاصيل العرض التدريبي والمواعيد أو حدود السعة.",
                NameEn: "Update Offering",
                NameAr: "تحديث العرض",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-offerings.update")
            ),
            new(
                Resource: "academy-offerings",
                Action: "delete",
                DescriptionEn: "Archive or delete a program offering.",
                DescriptionAr: "أرشفة أو حذف عرض تدريبي.",
                NameEn: "Delete Offering",
                NameAr: "حذف العرض",
                Category: "Academy Management",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-offerings.delete")
            ),

            // ── Trials & Assessments ──
            new(
                Resource: "academy-trials",
                Action: "view",
                DescriptionEn: "View trial applications, scheduled tryouts, and assessment queues.",
                DescriptionAr: "عرض طلبات تجارب الأداء ومواعيد الاختبارات وقوائم التقييم.",
                NameEn: "View Trials",
                NameAr: "عرض تجارب الأداء",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-trials.view")
            ),
            new(
                Resource: "academy-trials",
                Action: "create",
                DescriptionEn: "Submit or register a new trial applicant.",
                DescriptionAr: "تقديم أو تسجيل متقدم جديد لتجربة أداء.",
                NameEn: "Register Trial Applicant",
                NameAr: "تسجيل طلب تجربة",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-trials.create")
            ),
            new(
                Resource: "academy-trials",
                Action: "update",
                DescriptionEn: "Update trial application status, booking date, or assigned evaluator.",
                DescriptionAr: "تحديث حالة طلب التجربة أو موعد الحجز أو المدرب المقيم.",
                NameEn: "Update Trial",
                NameAr: "تحديث تجربة الأداء",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-trials.update")
            ),
            new(
                Resource: "academy-trials",
                Action: "review",
                DescriptionEn: "Record technical evaluations, trial decisions (accept/reject), and group recommendations.",
                DescriptionAr: "تسجيل التقييم الفني وقرارات تجارب الأداء وتوصيات المجموعات.",
                NameEn: "Review Trial Decision",
                NameAr: "مراجعة واعتماد نتيجة التجربة",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-trials.review")
            ),
            new(
                Resource: "academy-trials",
                Action: "delete",
                DescriptionEn: "Cancel or purge a trial record.",
                DescriptionAr: "إلغاء أو حذف سجل تجربة أداء.",
                NameEn: "Cancel Trial",
                NameAr: "إلغاء تجربة الأداء",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-trials.delete")
            ),

            // ── Enrollments ──
            new(
                Resource: "academy-enrollments",
                Action: "view",
                DescriptionEn: "View athlete enrollments, terms, and roster assignments.",
                DescriptionAr: "عرض اشتراكات وقوائم تسجيل الرياضيين في البرامج.",
                NameEn: "View Enrollments",
                NameAr: "عرض الاشتراكات",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-enrollments.view")
            ),
            new(
                Resource: "academy-enrollments",
                Action: "create",
                DescriptionEn: "Enroll an athlete into a program offering.",
                DescriptionAr: "تسجيل رياضي في عرض تدريبي بالأكاديمية.",
                NameEn: "Create Enrollment",
                NameAr: "تسجيل اشتراك جديد",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-enrollments.create")
            ),
            new(
                Resource: "academy-enrollments",
                Action: "update",
                DescriptionEn: "Modify enrollment details, billing preferences, or jersey assignments.",
                DescriptionAr: "تعديل بيانات الاشتراك أو تفضيلات الفوترة.",
                NameEn: "Update Enrollment",
                NameAr: "تحديث الاشتراك",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-enrollments.update")
            ),
            new(
                Resource: "academy-enrollments",
                Action: "cancel",
                DescriptionEn: "Terminate or withdraw an athlete enrollment.",
                DescriptionAr: "إلغاء أو إنهاء اشتراك رياضي.",
                NameEn: "Cancel Enrollment",
                NameAr: "إلغاء الاشتراك",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-enrollments.cancel")
            ),
            new(
                Resource: "academy-enrollments",
                Action: "transfer",
                DescriptionEn: "Transfer an enrolled athlete between groups, offerings, or branches.",
                DescriptionAr: "نقل رياضي مسجل بين المجموعات أو العروض أو الفروع.",
                NameEn: "Transfer Enrollment",
                NameAr: "نقل الاشتراك",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-enrollments.transfer")
            ),
            new(
                Resource: "academy-enrollments",
                Action: "commercial-override",
                DescriptionEn: "Authorize commercial exceptions and activate unpaid enrollments under credit terms or commercial waiver.",
                DescriptionAr: "اعتماد الاستثناءات التجارية وتفعيل الاشتراكات غير المسددة بموجب شروط ائتمانية أو إعفاء تجاري.",
                NameEn: "Commercial Enrollment Override",
                NameAr: "تجاوز تجاري للاشتراك",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-enrollments.commercial-override")
            ),
            new(
                Resource: "academy-enrollments",
                Action: "override",
                DescriptionEn: "Authorize enrollment status overrides, capacity exceptions, and late schedule placements.",
                DescriptionAr: "اعتماد تجاوزات حالة الاشتراك واستثناءات السعة والتسكين المتأخر.",
                NameEn: "Override Enrollment Rules",
                NameAr: "تجاوز قواعد الاشتراك",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-enrollments.override")
            ),

            // ── Training Groups ──
            new(
                Resource: "academy-groups",
                Action: "view",
                DescriptionEn: "View training groups, squad rosters, and assigned coaches.",
                DescriptionAr: "عرض المجموعات التدريبية وقوائم الفرق والمدربين.",
                NameEn: "View Training Groups",
                NameAr: "عرض المجموعات التدريبية",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-groups.view")
            ),
            new(
                Resource: "academy-groups",
                Action: "create",
                DescriptionEn: "Create new squad or developmental training groups.",
                DescriptionAr: "إنشاء مجموعات تدريبية أو فرق تطويرية جديدة.",
                NameEn: "Create Training Group",
                NameAr: "إنشاء مجموعة تدريبية",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-groups.create")
            ),
            new(
                Resource: "academy-groups",
                Action: "update",
                DescriptionEn: "Update training group criteria, maximum capacity, or assigned coaches.",
                DescriptionAr: "تحديث معايير المجموعة أو السعة أو تعيينات المدربين.",
                NameEn: "Update Training Group",
                NameAr: "تحديث المجموعة التدريبية",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-groups.update")
            ),
            new(
                Resource: "academy-groups",
                Action: "delete",
                DescriptionEn: "Disband or delete a training group.",
                DescriptionAr: "حل أو حذف مجموعة تدريبية.",
                NameEn: "Delete Training Group",
                NameAr: "حذف المجموعة التدريبية",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-groups.delete")
            ),

            // ── Training Sessions ──
            new(
                Resource: "academy-sessions",
                Action: "view",
                DescriptionEn: "View scheduled training sessions, times, and drill plans.",
                DescriptionAr: "عرض الحصص التدريبية المجدولة ومواعيدها.",
                NameEn: "View Training Sessions",
                NameAr: "عرض الحصص التدريبية",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-sessions.view")
            ),
            new(
                Resource: "academy-sessions",
                Action: "view-all",
                DescriptionEn: "View sessions beyond personal coaching assignments within the effective branch scope.",
                DescriptionAr: "عرض الحصص خارج التكليفات التدريبية الشخصية ضمن نطاق الفروع المصرّح به.",
                NameEn: "View Unassigned Training Sessions",
                NameAr: "عرض الحصص غير المعيّنة",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-sessions.view-all")
            ),
            new(
                Resource: "academy-sessions",
                Action: "create",
                DescriptionEn: "Schedule training sessions and field assignments.",
                DescriptionAr: "جدولة حصص تدريبية جديدة وتعيين الملاعب.",
                NameEn: "Schedule Session",
                NameAr: "جدولة حصة تدريبية",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-sessions.create")
            ),
            new(
                Resource: "academy-sessions",
                Action: "update",
                DescriptionEn: "Update session timings, field allocations, or lesson notes.",
                DescriptionAr: "تحديث مواعيد الحصة أو الملاعب أو الملاحظات.",
                NameEn: "Update Session",
                NameAr: "تحديث الحصة التدريبية",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-sessions.update")
            ),
            new(
                Resource: "academy-sessions",
                Action: "cancel",
                DescriptionEn: "Cancel a scheduled training session.",
                DescriptionAr: "إلغاء حصة تدريبية مجدولة.",
                NameEn: "Cancel Session",
                NameAr: "إلغاء الحصة التدريبية",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-sessions.cancel")
            ),

            // ── Attendance ──
            new(
                Resource: "academy-attendance",
                Action: "view",
                DescriptionEn: "View athlete check-in and attendance history.",
                DescriptionAr: "عرض سجلات الحضور والغياب للرياضيين.",
                NameEn: "View Attendance Records",
                NameAr: "عرض سجلات الحضور",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-attendance.view")
            ),
            new(
                Resource: "academy-attendance",
                Action: "record",
                DescriptionEn: "Take roll call and record attendance for a session.",
                DescriptionAr: "تسجيل حضور وغياب اللاعبين في الحصة التدريبية.",
                NameEn: "Record Attendance",
                NameAr: "تسجيل الحضور",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-attendance.record")
            ),
            new(
                Resource: "academy-attendance",
                Action: "override",
                DescriptionEn: "Override historical attendance marks or excused absences.",
                DescriptionAr: "تعديل سجلات حضور سابقة أو اعتماد الأعذار الرسمية.",
                NameEn: "Override Attendance",
                NameAr: "تعديل الحضور التاريخي",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-attendance.override")
            ),

            // ── External Locations ──
            new(
                Resource: "academy-locations",
                Action: "view",
                DescriptionEn: "View external unmanaged locations, training facilities, and field notes.",
                DescriptionAr: "عرض المواقع الخارجية والمرافق التدريبية المستأجرة.",
                NameEn: "View External Locations",
                NameAr: "عرض المواقع الخارجية",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-locations.view")
            ),
            new(
                Resource: "academy-locations",
                Action: "create",
                DescriptionEn: "Register an external unmanaged training location.",
                DescriptionAr: "تسجيل موقع تدريب خارجي غير مدار.",
                NameEn: "Register Location",
                NameAr: "تسجيل موقع خارجي",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-locations.create")
            ),
            new(
                Resource: "academy-locations",
                Action: "update",
                DescriptionEn: "Update external location details, addresses, and access instructions.",
                DescriptionAr: "تحديث بيانات الموقع الخارجي والعنوان وتعليمات الدخول.",
                NameEn: "Update Location",
                NameAr: "تحديث الموقع الخارجي",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-locations.update")
            ),
            new(
                Resource: "academy-locations",
                Action: "delete",
                DescriptionEn: "Archive or delete an external location.",
                DescriptionAr: "أرشفة أو حذف موقع خارجي.",
                NameEn: "Delete Location",
                NameAr: "حذف الموقع الخارجي",
                Category: "Academy Operations",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-locations.delete")
            ),

            // ── Skill & Performance Assessments ──
            new(
                Resource: "academy-assessments",
                Action: "view",
                DescriptionEn: "View athlete technical assessments, physical benchmarks, and progression cards.",
                DescriptionAr: "عرض التقييمات الفنية ومؤشرات الأداء وبطاقات التقدم للرياضيين.",
                NameEn: "View Assessments",
                NameAr: "عرض التقييمات",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-assessments.view")
            ),
            new(
                Resource: "academy-assessments",
                Action: "record",
                DescriptionEn: "Score athlete skills, conduct periodic skill evaluations, and upload drill metrics.",
                DescriptionAr: "تسجيل درجات المهارات والتقييمات الدورية ومقاييس التمارين.",
                NameEn: "Record Assessment",
                NameAr: "تسجيل تقييم مهارات",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-assessments.record")
            ),
            new(
                Resource: "academy-assessments",
                Action: "update",
                DescriptionEn: "Revise or sign off on athlete technical evaluations.",
                DescriptionAr: "تعديل أو اعتماد التقييمات الفنية للرياضيين.",
                NameEn: "Update Assessment",
                NameAr: "تحديث التقييم",
                Category: "Academy Delivery",
                RequiredModule: "Academy",
                RequiredFeature: "Academy.Enabled",
                DefaultRoles: GetRolesForPermission("academy-assessments.update")
            )
        };

    private static IReadOnlyList<string> GetRolesForPermission(string permissionKey)
    {
        var roles = new List<string>();
        foreach (var (roleCode, permissions) in AcademyRoleTemplateCatalog.RolePermissions)
        {
            if (permissions.Contains(permissionKey))
            {
                roles.Add(roleCode);
            }
        }
        return roles;
    }
}
