using Core.Application.Abstractions.Seeding;

namespace Finance.Infrastructure.Providers;

/// <summary>
/// Finance module permission provider. Finance owns receivables, manual/external payment facts,
/// allocations, refunds/credits when introduced, and sensitive money actions.
/// </summary>
public sealed class FinancePermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Finance";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            new(Resource: "finance.accounts", Action: "view", DescriptionEn: "View chart of accounts.", DescriptionAr: "عرض دليل الحسابات.", NameEn: "View Accounts", NameAr: "عرض الحسابات", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.accounts", Action: "create", DescriptionEn: "Create chart of accounts entries.", DescriptionAr: "إنشاء حسابات في الدليل.", NameEn: "Create Accounts", NameAr: "إنشاء الحسابات", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.accounts", Action: "update", DescriptionEn: "Update chart of accounts entries.", DescriptionAr: "تعديل حسابات الدليل.", NameEn: "Update Accounts", NameAr: "تعديل الحسابات", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.accounts", Action: "delete", DescriptionEn: "Request account deletion.", DescriptionAr: "طلب حذف حساب.", NameEn: "Delete Accounts", NameAr: "حذف الحسابات", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.periods", Action: "view", DescriptionEn: "View fiscal accounting periods.", DescriptionAr: "عرض الفترات المحاسبية.", NameEn: "View Periods", NameAr: "عرض الفترات المحاسبية", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.periods", Action: "create", DescriptionEn: "Create fiscal accounting periods.", DescriptionAr: "إنشاء فترات محاسبية.", NameEn: "Create Periods", NameAr: "إنشاء الفترات المحاسبية", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.periods", Action: "update", DescriptionEn: "Update open accounting periods.", DescriptionAr: "تعديل الفترات المحاسبية المفتوحة.", NameEn: "Update Periods", NameAr: "تعديل الفترات المحاسبية", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.periods", Action: "close", DescriptionEn: "Close open accounting periods.", DescriptionAr: "إغلاق الفترات المحاسبية.", NameEn: "Close Periods", NameAr: "إغلاق الفترات المحاسبية", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.periods", Action: "reopen", DescriptionEn: "Reopen closed accounting periods.", DescriptionAr: "إعادة فتح الفترات المحاسبية المغلقة.", NameEn: "Reopen Periods", NameAr: "إعادة فتح الفترات", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.periods", Action: "lock", DescriptionEn: "Permanently lock accounting periods.", DescriptionAr: "قفل الفترات المحاسبية نهائياً.", NameEn: "Lock Periods", NameAr: "قفل الفترات المحاسبية", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.journals", Action: "view", DescriptionEn: "View double-entry journal entries.", DescriptionAr: "عرض القيود المحاسبية.", NameEn: "View Journal Entries", NameAr: "عرض القيود المحاسبية", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.journals", Action: "create", DescriptionEn: "Create draft journal entries.", DescriptionAr: "إنشاء قيود محاسبية مسودة.", NameEn: "Create Journal Entries", NameAr: "إنشاء القيود المحاسبية", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.journals", Action: "update", DescriptionEn: "Edit or remove draft journal entries.", DescriptionAr: "تعديل أو حذف القيود المسودة.", NameEn: "Update Journal Entries", NameAr: "تعديل القيود المحاسبية", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.journals", Action: "approve", DescriptionEn: "Approve balanced draft journal entries before posting.", DescriptionAr: "اعتماد القيود المحاسبية المتوازنة قبل الترحيل.", NameEn: "Approve Journal Entries", NameAr: "اعتماد القيود المحاسبية", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.journals", Action: "post", DescriptionEn: "Post balanced journal entries.", DescriptionAr: "ترحيل القيود المحاسبية المتوازنة.", NameEn: "Post Journal Entries", NameAr: "ترحيل القيود المحاسبية", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.journals", Action: "reverse", DescriptionEn: "Reverse posted journal entries.", DescriptionAr: "عكس القيود المحاسبية المرحلة.", NameEn: "Reverse Journal Entries", NameAr: "عكس القيود المحاسبية", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.journals", Action: "delete", DescriptionEn: "Delete draft journal entries.", DescriptionAr: "حذف القيود المسودة.", NameEn: "Delete Journal Entries", NameAr: "حذف القيود المحاسبية", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.ledger", Action: "view", DescriptionEn: "View account general ledger movements and balances derived from posted entries.", DescriptionAr: "عرض حركات وأرصدة دفتر الأستاذ العام المستخرجة من القيود المرحلة.", NameEn: "View General Ledger", NameAr: "عرض دفتر الأستاذ العام", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.trial-balance", Action: "view", DescriptionEn: "View balanced trial balance schedules derived from posted entries.", DescriptionAr: "عرض جداول ميزان المراجعة المتوازن المستخرجة من القيود المرحلة.", NameEn: "View Trial Balance", NameAr: "عرض ميزان المراجعة", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.expenses", Action: "view", DescriptionEn: "View company operating expenses, attachments, and history.", DescriptionAr: "عرض المصروفات التشغيلية للشركة والمرفقات وسجل التغييرات.", NameEn: "View Expenses", NameAr: "عرض المصروفات", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.expenses", Action: "create", DescriptionEn: "Create draft operating expenses and upload receipts.", DescriptionAr: "إنشاء مسودات المصروفات التشغيلية ورفع الإيصالات.", NameEn: "Create Expenses", NameAr: "إنشاء المصروفات", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.expenses", Action: "update", DescriptionEn: "Edit draft operating expenses and manage draft attachments.", DescriptionAr: "تعديل مسودات المصروفات وإدارة مرفقات المسودة.", NameEn: "Edit Expenses", NameAr: "تعديل المصروفات", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.expenses", Action: "submit", DescriptionEn: "Submit draft operating expenses for approval.", DescriptionAr: "إرسال مسودات المصروفات للاعتماد.", NameEn: "Submit Expenses", NameAr: "إرسال المصروفات للاعتماد", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.expenses", Action: "approve", DescriptionEn: "Approve submitted operating expenses.", DescriptionAr: "اعتماد المصروفات التشغيلية المقدمة.", NameEn: "Approve Expenses", NameAr: "اعتماد المصروفات", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.expenses", Action: "reject", DescriptionEn: "Reject submitted operating expenses with a reason.", DescriptionAr: "رفض المصروفات المقدمة مع ذكر السبب.", NameEn: "Reject Expenses", NameAr: "رفض المصروفات", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.expenses", Action: "post", DescriptionEn: "Post approved operating expenses to double-entry accounting.", DescriptionAr: "ترحيل المصروفات المعتمدة إلى القيود المحاسبية.", NameEn: "Post Expenses", NameAr: "ترحيل المصروفات", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.expenses", Action: "cancel", DescriptionEn: "Cancel unposted expenses or reverse posted expense postings.", DescriptionAr: "إلغاء المصروفات غير المرحلة أو عكس ترحيل المصروفات المرحلة.", NameEn: "Cancel Expenses", NameAr: "إلغاء المصروفات", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.expense-categories", Action: "manage", DescriptionEn: "Create, edit, and activate or deactivate expense categories.", DescriptionAr: "إنشاء وتعديل وتفعيل أو تعطيل فئات المصروفات.", NameEn: "Manage Expense Categories", NameAr: "إدارة فئات المصروفات", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(Resource: "finance.expense-reports", Action: "view", DescriptionEn: "View financial expense breakdown and reconciliation reports.", DescriptionAr: "عرض تقارير تحليل ومطابقة المصروفات المالية.", NameEn: "View Financial Expense Reports", NameAr: "عرض تقارير المصروفات المالية", Category: "Finance", RequiredModule: "Finance", RequiredFeature: "Finance.Enabled"),
            new(
                Resource: "finance.receivables",
                Action: "view",
                DescriptionEn: "View customer receivables, invoice balances, and outstanding amounts.",
                DescriptionAr: "عرض مستحقات العملاء وأرصدة الفواتير والمبالغ المتبقية.",
                NameEn: "View Receivables",
                NameAr: "عرض المستحقات",
                Category: "Finance",
                RequiredModule: "Finance",
                RequiredFeature: "Finance.Enabled"
            ),
            new(
                Resource: "finance.receivables",
                Action: "create",
                DescriptionEn: "Create receivables from an approved booking price snapshot.",
                DescriptionAr: "إنشاء مستحقات من لقطة سعر حجز معتمدة.",
                NameEn: "Create Receivable",
                NameAr: "إنشاء مستحق",
                Category: "Finance",
                RequiredModule: "Finance",
                RequiredFeature: "Finance.Enabled"
            ),
            new(
                Resource: "finance.payments",
                Action: "view",
                DescriptionEn: "View recorded manual or external payments and allocations.",
                DescriptionAr: "عرض المدفوعات اليدوية أو الخارجية المسجلة وتخصيصاتها.",
                NameEn: "View Payments",
                NameAr: "عرض المدفوعات",
                Category: "Finance",
                RequiredModule: "Finance",
                RequiredFeature: "Finance.Enabled"
            ),
            new(
                Resource: "finance.payments",
                Action: "create",
                DescriptionEn: "Record a manual or external payment fact without processing money.",
                DescriptionAr: "تسجيل واقعة دفع يدوية أو خارجية دون معالجة مالية مباشرة.",
                NameEn: "Record Payment",
                NameAr: "تسجيل دفعة",
                Category: "Finance",
                RequiredModule: "Finance",
                RequiredFeature: "Finance.Enabled"
            ),
            new(
                Resource: "finance.payment-allocations",
                Action: "update",
                DescriptionEn: "Allocate a recorded payment against receivables.",
                DescriptionAr: "تخصيص دفعة مسجلة على المستحقات.",
                NameEn: "Allocate Payment",
                NameAr: "تخصيص الدفعة",
                Category: "Finance",
                RequiredModule: "Finance",
                RequiredFeature: "Finance.Enabled"
            ),
            new(
                Resource: "finance.receipts",
                Action: "create",
                DescriptionEn: "Issue an acknowledgement receipt for a recorded payment without processing money.",
                DescriptionAr: "إصدار إيصال إقرار لدفعة مسجلة دون معالجة مالية مباشرة.",
                NameEn: "Issue Payment Receipt",
                NameAr: "إصدار إيصال دفع",
                Category: "Finance",
                RequiredModule: "Finance",
                RequiredFeature: "Finance.Enabled"
            ),
            new(
                Resource: "finance.refunds",
                Action: "approve",
                DescriptionEn: "Approve explicit refund or credit actions. Sensitive and separate from reservation cancellation.",
                DescriptionAr: "اعتماد إجراءات استرداد أو ائتمان صريحة. صلاحية حساسة ومنفصلة عن إلغاء الحجز.",
                NameEn: "Approve Refund",
                NameAr: "اعتماد الاسترداد",
                Category: "Finance",
                RequiredModule: "Finance",
                RequiredFeature: "Finance.Enabled"
            ),
        }.AsReadOnly();
}
