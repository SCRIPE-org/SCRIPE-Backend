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
