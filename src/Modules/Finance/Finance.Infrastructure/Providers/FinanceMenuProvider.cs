using Core.Application.Abstractions.Seeding;

namespace Finance.Infrastructure.Providers;

/// <summary>
/// Finance contributes money screens to the shared Venue workspace. It does not own a separate
/// operator workspace for this Venue completion wave.
/// </summary>
public sealed class FinanceMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Finance";

    public WorkspaceDefinition Workspace => new(
        Key: "venue",
        NameEn: "Venue",
        NameAr: "المنشآت",
        Icon: "LayoutGrid",
        SortOrder: 30,
        ColorHue: 342,
        ColorChroma: 0.18,
        Type: WorkspaceType.Module,
        ContextScope: WorkspaceContextScope.TenantOnly,
        FeatureFlag: "Finance.Enabled",
        HomeRoute: "/venue"
    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            new(
                Slug: "venue-money-group",
                NameEn: "Money",
                NameAr: "المال",
                Icon: "WalletCards",
                FeatureFlag: "Finance.Enabled",
                SortOrder: 80,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "venue-receivables",
                        NameEn: "Receivables",
                        NameAr: "المستحقات",
                        Icon: "ReceiptText",
                        Route: "/venue/money/receivables",
                        Resource: "finance.receivables",
                        FeatureFlag: "Finance.Enabled",
                        SortOrder: 1),
                    new(
                        Slug: "venue-payments",
                        NameEn: "Payments",
                        NameAr: "المدفوعات",
                        Icon: "CreditCard",
                        Route: "/venue/money/payments",
                        Resource: "finance.payments",
                        FeatureFlag: "Finance.Enabled",
                        SortOrder: 2),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
