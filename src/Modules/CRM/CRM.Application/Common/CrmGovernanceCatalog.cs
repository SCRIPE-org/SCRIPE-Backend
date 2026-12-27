using CRM.Application.DTOs.Catalogs;

namespace CRM.Application.Common;

/// <summary>
/// Provides the canonical server-authoritative CRM Workflow &amp; Governance Catalog.
/// </summary>
public static partial class CrmGovernanceCatalog
{
    public static CrmGovernanceCatalogDto GetCatalog() =>
        new(
            RuleCatalog:
            [
                new(
                    "restrict.approval_required",
                    "restrict",
                    "Block transition until approval",
                    "حظر الانتقال حتى اعتماد الدور أو المسؤول",
                    "Require explicit Role or Record Principal approval before moving into the target stage.",
                    "يتطلب موافقة صريحة من الدور أو المسؤول المحدد قبل الانتقال.",
                    new Dictionary<string, string>
                    {
                        ["principals"] = "role:sales_manager,principal:record.owner_manager",
                        ["quorum"] = "any",
                    }
                ),
                new(
                    "restrict.approval_matrix",
                    "restrict",
                    "Multi-Tier Value & Risk Approval Matrix",
                    "مصفوفة الاعتماد متعددة المستويات حسب القيمة والمخاطر",
                    "Route high-value deals through tiered approval thresholds.",
                    "توجيه الصفقات الكبرى عبر مستويات اعتماد متدرجة حسب القيمة المالية.",
                    new Dictionary<string, string>
                    {
                        ["tier1MinAmount"] = "100000",
                        ["tier1Roles"] = "role:sales_manager",
                        ["tier2MinAmount"] = "500000",
                        ["tier2Roles"] = "role:commercial_director,role:finance_controller",
                        ["quorum"] = "all",
                    }
                ),
                new(
                    "restrict.subtasks_completed",
                    "restrict",
                    "Restrict based on subtasks & activities",
                    "تقييد بناءً على اكتمال المهام والأنشطة",
                    "Block transition when there are open mandatory Activities or Subtasks on this record.",
                    "منع الانتقال عند وجود أنشطة أو مهام فرعية مفتوحة غير مكتملة."
                ),
                new(
                    "restrict.api_only",
                    "restrict",
                    "Restrict from all users (API / Automation only)",
                    "تقييد عن جميع المستخدمين (الأتمتة فقط)",
                    "Allow transition only via webhooks or system events.",
                    "قصر الانتقال على الأتمتة وأحداث النظام فقط."
                ),
                new(
                    "restrict.field_value",
                    "restrict",
                    "Restrict based on field value",
                    "تقييد بناءً على قيمة حقل محدد",
                    "Allow transition only when a specified CRM or custom field matches the configured threshold.",
                    "السماح بالانتقال فقط عندما تطابق قيمة الحقل الشرط المحدد.",
                    new Dictionary<string, string>
                    {
                        ["fieldKey"] = "estimatedAmount",
                        ["operator"] = "greater_than",
                        ["value"] = "0",
                    }
                ),
                new(
                    "restrict.prior_status",
                    "restrict",
                    "Restrict based on prior status history",
                    "تقييد بناءً على المرور بمرحلة سابقة",
                    "Ensure the record has previously passed through a required qualification or compliance stage.",
                    "التأكد من مرور السجل بمرحلة تأهيل أو امتثال سابقة مطلوبة.",
                    new Dictionary<string, string> { ["requiredStageKey"] = "default.discovery" }
                ),
                new(
                    "restrict.separation_of_duties",
                    "restrict",
                    "Restrict to or from last user (Four-Eyes Principle)",
                    "مبدأ الرقابة الثنائية (منع نفس المستخدم الأخير)",
                    "Prevent the user who performed the previous transition from executing this approval transition.",
                    "منع المستخدم الذي نفذ الانتقال السابق من اعتماد هذا الانتقال."
                ),
                new(
                    "restrict.roles_permissions",
                    "restrict",
                    "Restrict to roles, principals or permissions",
                    "تقييد حسب الأدوار أو المسؤولين أو الصلاحيات",
                    "Only users matching the selected CRM Role, Record Principal, or PBAC permission can execute this transition.",
                    "السماح فقط للمستخدمين الذين يطابقون الدور أو المسؤول النسبى أو الصلاحية المحددة.",
                    new Dictionary<string, string>
                    {
                        ["principals"] = "role:sales_manager,principal:record.owner",
                        ["permissions"] = "crm.opportunities.stage.override",
                        ["quorum"] = "any",
                    }
                ),
                new(
                    "input.prompt_fields",
                    "input",
                    "Prompt for fields during transition",
                    "طلب إدخال حقول أثناء الانتقال",
                    "Open a dynamic transition screen prompting the user to fill missing exit/entry fields inline.",
                    "فتح نافذة ديناميكية لطلب استكمال الحقول المطلوبة أثناء الانتقال.",
                    new Dictionary<string, string>
                    {
                        ["fields"] = "estimatedAmount,targetCloseDate",
                    }
                ),
                new(
                    "input.require_reason_and_note",
                    "input",
                    "Require structured reason code & audit note",
                    "إلزام برمز السبب وملاحظة التدقيق",
                    "Prompt for a structured reason code and mandatory audit comment before completing the move.",
                    "طلب رمز سبب مهيكل وتعليق تدقيق إلزامي قبل إتمام الانتقال."
                ),
                new(
                    "validate.verified_contact",
                    "validate",
                    "Validate verified Customer Account / Contact linked",
                    "التحقق من ربط حساب عميل موثق",
                    "Ensure a verified Company Account or Individual Contact is linked to the Deal/Lead.",
                    "التأكد من ربط حساب شركة أو عميل موثق بالصفقة."
                ),
                new(
                    "validate.buying_committee_role",
                    "validate",
                    "Validate Buying Committee Contact Role present",
                    "التحقق من وجود صاحب قرار في لجنة الشراء",
                    "Require a linked Contact with a designated Buying Committee Role.",
                    "اشتراط وجود جهة اتصال بدور محدد في لجنة الشراء.",
                    new Dictionary<string, string> { ["requiredRole"] = "DecisionMaker" }
                ),
                new(
                    "validate.financial_forecast",
                    "validate",
                    "Validate Estimated Amount & Future Close Date",
                    "التحقق من القيمة المالية وتاريخ الإغلاق المستقبلي",
                    "Verify that Estimated Amount > 0 and Target Close Date is a valid future date.",
                    "التحقق من أن القيمة المقدرة أكبر من صفر وتاريخ الإغلاق في المستقبل.",
                    new Dictionary<string, string> { ["minAmount"] = "1000" }
                ),
                new(
                    "validate.active_quote",
                    "validate",
                    "Validate active Commercial Quote attached",
                    "التحقق من إرفاق عرض سعر تجاري نشط",
                    "Verify that an approved or active commercial proposal/quote is attached before negotiation.",
                    "التأكد من وجود عرض سعر نشط مرتبط بالصفقة قبل التفاوض."
                ),
                new(
                    "validate.multi_condition",
                    "validate",
                    "Validate multi-condition field expressions",
                    "التحقق من تعبيرات الحقول متعددة الشروط",
                    "Evaluate multiple AND/OR field conditions before allowing the transition.",
                    "تقييم شروط حقول متعددة (AND/OR) قبل السماح بالانتقال.",
                    new Dictionary<string, string>
                    {
                        ["conditionJoin"] = "AND",
                        ["conditionsJson"] = "[]",
                    }
                ),
                new(
                    "validate.stage_playbook_completed",
                    "validate",
                    "Validate Stage Playbook Tasks Completed",
                    "التحقق من اكتمال مهام دليل المرحلة",
                    "Ensure all mandatory stage playbook checklist items are completed before exiting the stage.",
                    "التأكد من إتمام كافة مهام دليل المرحلة الإلزامية قبل الخروج من المرحلة."
                ),
                new(
                    "action.convert_lead_to_deal",
                    "actions",
                    "Auto-Convert Lead to Deal in target pipeline",
                    "تحويل العميل المحتمل تلقائياً إلى صفقة",
                    "Automatically convert the Lead into a Deal, link the Account/Contact, and place in the target Deal pipeline.",
                    "تحويل العميل المحتمل تلقائياً إلى صفقة وربط الحساب وجهة الاتصال."
                ),
                new(
                    "action.create_followup_task",
                    "actions",
                    "Auto-create SLA follow-up Activity / Task",
                    "إنشاء مهمة متابعة تلقائية",
                    "Automatically generate a follow-up Activity/Task assigned to the record owner upon transition.",
                    "إنشاء نشاط أو مهمة متابعة تلقائياً لمالك السجل فور الانتقال.",
                    new Dictionary<string, string>
                    {
                        ["taskSubject"] = "Follow up on stage transition",
                        ["dueInDays"] = "2",
                    }
                ),
                new(
                    "action.update_field",
                    "actions",
                    "Update record field or win probability",
                    "تحديث حقل في السجل أو نسبة الفوز",
                    "Automatically set or clear a specified field or synchronize stage win probability.",
                    "تحديث قيمة حقل محدد أو مزامنة احتمالية الفوز تلقائياً.",
                    new Dictionary<string, string>
                    {
                        ["fieldKey"] = "winProbabilityPercent",
                        ["value"] = "75",
                    }
                ),
                new(
                    "action.emit_event_webhook",
                    "actions",
                    "Emit Domain Event & Outbound CRM Webhook",
                    "إطلاق حدث النظام وإشعار Webhook خارجي",
                    "Publish the configured Domain Event to the Outbox and trigger external CRM/webhook integrations.",
                    "نشر حدث النطاق وإطلاق تكامل Webhook للأنظمة الخارجية.",
                    new Dictionary<string, string> { ["eventKey"] = "DealStageTransitionedEvent" }
                ),
            ],
            RecordPrincipals:
            [
                new(
                    "principal:record.owner",
                    "Record Owner (Assignee)",
                    "مالك السجل (المسؤول المعين)",
                    "Dynamic ABAC principal resolved to the user currently assigned to own the Deal/Lead.",
                    "يتحدد تلقائياً بالمستخدم المعين حالياً كمالك للصفقة أو العميل المحتمل."
                ),
                new(
                    "principal:record.creator",
                    "Record Creator (Reporter)",
                    "منشئ السجل",
                    "Dynamic ABAC principal resolved to the user who originally created the record.",
                    "يتحدد تلقائياً بالمستخدم الذي أنشأ السجل في البداية."
                ),
                new(
                    "principal:record.owner_manager",
                    "Owner's Line Manager",
                    "المدير المباشر للمالك",
                    "Dynamic ABAC principal resolved to the direct reporting manager of the Record Owner.",
                    "يتحدد تلقائياً بالمدير المباشر لمالك السجل."
                ),
                new(
                    "principal:record.team_lead",
                    "Commercial Team Lead",
                    "قائد الفريق التجاري",
                    "Dynamic ABAC principal resolved to the lead of the assigned territory or sales pod.",
                    "يتحدد تلقائياً بقائد الفريق التجاري أو المنطقة البيعية."
                ),
                new(
                    "principal:record.not_last_actor",
                    "Four-Eyes: Not Previous Transition Actor",
                    "مبدأ الرقابة الثنائية: غير منفذ الانتقال السابق",
                    "Enforces separation of duties by requiring a different user than the last stage actor.",
                    "يفرض فصل المهام باشتراط مستخدم مختلف عن منفذ الانتقال السابق."
                ),
            ],
            ScopedPermissions: GetScopedPermissions(),
            SystemFields: GetSystemFields(),
            RuleOperators: GetRuleOperators(),
            DefaultScopedRoles: GetDefaultScopedRoles(),
            DefaultBuyingCommitteeRoles: GetDefaultBuyingCommitteeRoles()
        );
}
