using AstraFlow.Mapper;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;

namespace Finance.Application.Queries;

/// <summary>Builds ordered hierarchy trees, parent rollups, and six-column trial balance rows.</summary>
internal static class TrialBalanceCalculator
{
    public static (
        IReadOnlyList<TrialBalanceRowDto> Rows,
        decimal TotalOpenDr,
        decimal TotalOpenCr,
        decimal TotalPeriodDr,
        decimal TotalPeriodCr,
        decimal TotalCloseDr,
        decimal TotalCloseCr
    ) BuildRows(
        IReadOnlyList<AccountingAccount> accounts,
        IReadOnlyList<AccountMovementTotals> openingList,
        IReadOnlyList<AccountMovementTotals> periodList,
        bool includeHierarchy,
        bool includeZeroBalances,
        SecureIdMapper idMapper
    )
    {
        var openingMap = openingList.ToDictionary(x => x.AccountingAccountId);
        var periodMap = periodList.ToDictionary(x => x.AccountingAccountId);

        var ordered = OrderHierarchy(accounts, out var childrenMap, out var levels);
        var totalsByAccount = new Dictionary<Guid, (decimal NetOpen, decimal PeriodDr, decimal PeriodCr)>(accounts.Count);

        foreach (var account in ordered)
        {
            openingMap.TryGetValue(account.Id, out var o);
            periodMap.TryGetValue(account.Id, out var p);
            var netOpen = (o?.TotalDebit ?? 0m) - (o?.TotalCredit ?? 0m);
            totalsByAccount[account.Id] = (netOpen, p?.TotalDebit ?? 0m, p?.TotalCredit ?? 0m);
        }

        if (includeHierarchy)
        {
            RollupParents(ordered, childrenMap, totalsByAccount);
        }

        decimal totalOpenDr = 0m,
            totalOpenCr = 0m,
            totalPeriodDr = 0m,
            totalPeriodCr = 0m,
            totalCloseDr = 0m,
            totalCloseCr = 0m;

        var rows = new List<TrialBalanceRowDto>(ordered.Count);
        foreach (var acc in ordered)
        {
            if (!includeHierarchy && !acc.IsPostable)
                continue;

            var (netOpen, periodDr, periodCr) = totalsByAccount[acc.Id];
            var netClose = netOpen + periodDr - periodCr;
            var (openDr, openCr) = SplitDrCr(netOpen);
            var (closeDr, closeCr) = SplitDrCr(netClose);

            if (acc.IsPostable)
            {
                totalOpenDr += openDr;
                totalOpenCr += openCr;
                totalPeriodDr += periodDr;
                totalPeriodCr += periodCr;
                totalCloseDr += closeDr;
                totalCloseCr += closeCr;
            }

            if (
                !includeZeroBalances
                && openDr == 0m
                && openCr == 0m
                && periodDr == 0m
                && periodCr == 0m
                && closeDr == 0m
                && closeCr == 0m
            )
            {
                continue;
            }

            rows.Add(
                new TrialBalanceRowDto(
                    idMapper.Encrypt(acc.Id),
                    acc.ParentAccountId.HasValue ? idMapper.Encrypt(acc.ParentAccountId.Value) : null,
                    levels.TryGetValue(acc.Id, out var level) ? level : 0,
                    acc.Code,
                    acc.NameEn,
                    acc.NameAr,
                    acc.AccountType,
                    acc.NormalBalance,
                    acc.IsPostable,
                    acc.IsActive,
                    openDr,
                    openCr,
                    periodDr,
                    periodCr,
                    closeDr,
                    closeCr
                )
            );
        }

        return (rows, totalOpenDr, totalOpenCr, totalPeriodDr, totalPeriodCr, totalCloseDr, totalCloseCr);
    }

    private static List<AccountingAccount> OrderHierarchy(
        IReadOnlyList<AccountingAccount> accounts,
        out Dictionary<Guid, List<Guid>> childrenMap,
        out Dictionary<Guid, int> levels
    )
    {
        var byId = accounts.ToDictionary(a => a.Id);
        var childLinks = accounts.ToDictionary(a => a.Id, _ => new List<Guid>());
        var roots = new List<AccountingAccount>();
        foreach (var a in accounts.OrderBy(a => a.Code, StringComparer.Ordinal))
        {
            if (a.ParentAccountId.HasValue && byId.ContainsKey(a.ParentAccountId.Value))
                childLinks[a.ParentAccountId.Value].Add(a.Id);
            else
                roots.Add(a);
        }

        var result = new List<AccountingAccount>(accounts.Count);
        var depthMap = new Dictionary<Guid, int>(accounts.Count);
        var visited = new HashSet<Guid>();
        void Visit(AccountingAccount node, int level)
        {
            if (!visited.Add(node.Id)) return;
            depthMap[node.Id] = level;
            result.Add(node);
            foreach (var childId in childLinks[node.Id])
                Visit(byId[childId], level + 1);
        }
        foreach (var root in roots) Visit(root, 0);
        childrenMap = childLinks;
        levels = depthMap;
        return result;
    }

    private static void RollupParents(
        IReadOnlyList<AccountingAccount> dfsOrder,
        IReadOnlyDictionary<Guid, List<Guid>> childrenMap,
        IDictionary<Guid, (decimal NetOpen, decimal PeriodDr, decimal PeriodCr)> totals
    )
    {
        for (var i = dfsOrder.Count - 1; i >= 0; i--)
        {
            var node = dfsOrder[i];
            if (node.IsPostable) continue;
            var children = childrenMap[node.Id];
            if (children.Count == 0) continue;

            var own = totals[node.Id];
            decimal open = own.NetOpen, pDr = own.PeriodDr, pCr = own.PeriodCr;
            foreach (var childId in children)
            {
                var c = totals[childId];
                open += c.NetOpen;
                pDr += c.PeriodDr;
                pCr += c.PeriodCr;
            }
            totals[node.Id] = (open, pDr, pCr);
        }
    }

    private static (decimal Debit, decimal Credit) SplitDrCr(decimal net) =>
        net >= 0m ? (net, 0m) : (0m, -net);
}
