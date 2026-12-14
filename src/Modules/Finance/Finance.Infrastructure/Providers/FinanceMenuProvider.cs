using Core.Application.Abstractions.Seeding;

namespace Finance.Infrastructure.Providers;

/// <summary>
/// Sovereign workspace and navigation menu provider for the Finance module.
/// Contributes the standalone "finance" module workspace while preserving Venue's own
/// operational money views inside <c>VenueMenuProvider</c>.
/// </summary>
public sealed class FinanceMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Finance";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "finance",
            NameEn: "Finance",
            NameAr: "المالية",
            Icon: "WalletCards",
            SortOrder: 32,
            ColorHue: 158,
            ColorChroma: 0.16,
            Type: WorkspaceType.Module,
            ContextScope: WorkspaceContextScope.TenantOnly,
            FeatureFlag: "Finance.Enabled",
            HomeRoute: "/finance"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            new(
                Slug: "finance-group-operations",
                NameEn: "Finance",
                NameAr: "المالية",
                Icon: "WalletCards",
                Route: null,
                SortOrder: 10,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "finance-overview",
                        NameEn: "Overview",
                        NameAr: "نظرة عامة",
                        Route: "/finance",
                        Icon: "LayoutDashboard",
                        Resource: "finance.receivables",
                        SortOrder: 1
                    ),
                    new(
                        Slug: "finance-receivables",
                        NameEn: "Receivables",
                        NameAr: "المستحقات",
                        Route: "/finance/receivables",
                        Icon: "ReceiptText",
                        Resource: "finance.receivables",
                        SortOrder: 2
                    ),
                    new(
                        Slug: "finance-payments",
                        NameEn: "Payments",
                        NameAr: "المدفوعات",
                        Route: "/finance/payments",
                        Icon: "Banknote",
                        Resource: "finance.payments",
                        SortOrder: 3
                    ),
                    new(
                        Slug: "finance-accounts",
                        NameEn: "Chart of Accounts",
                        NameAr: "دليل الحسابات",
                        Route: "/finance/accounts",
                        Icon: "Landmark",
                        Resource: "finance.accounts",
                        SortOrder: 4
                    ),
                    new(
                        Slug: "finance-periods",
                        NameEn: "Accounting Periods",
                        NameAr: "الفترات المحاسبية",
                        Route: "/finance/periods",
                        Icon: "CalendarRange",
                        Resource: "finance.periods",
                        SortOrder: 5
                    ),
                    new(
                        Slug: "finance-journals",
                        NameEn: "Journal Entries",
                        NameAr: "القيود المحاسبية",
                        Route: "/finance/journals",
                        Icon: "FileSpreadsheet",
                        Resource: "finance.journals",
                        SortOrder: 6
                    ),
                    new(
                        Slug: "finance-ledger",
                        NameEn: "General Ledger",
                        NameAr: "دفتر الأستاذ العام",
                        Route: "/finance/ledger",
                        Icon: "BookOpen",
                        Resource: "finance.ledger",
                        SortOrder: 7
                    ),
                    new(
                        Slug: "finance-trial-balance",
                        NameEn: "Trial Balance",
                        NameAr: "ميزان المراجعة",
                        Route: "/finance/trial-balance",
                        Icon: "Scale",
                        Resource: "finance.trial-balance",
                        SortOrder: 8
                    ),
                    new(
                        Slug: "finance-expenses",
                        NameEn: "Expenses",
                        NameAr: "المصروفات",
                        Route: "/finance/expenses",
                        Icon: "Receipt",
                        Resource: "finance.expenses",
                        SortOrder: 9
                    ),
                }
            ),
        };
}
