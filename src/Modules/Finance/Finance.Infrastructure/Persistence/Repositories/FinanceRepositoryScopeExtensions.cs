using Core.Domain.Enums;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;

namespace Finance.Infrastructure.Persistence.Repositories;

internal static class FinanceRepositoryScopeExtensions
{
    public static bool HasAnyAllowedCoordinate(this FinanceScopeQueryFilter scope) =>
        scope.AllowedBranchIds.Count > 0
        || scope.AllowedDepartmentIds.Count > 0
        || scope.AllowedSiteIds.Count > 0
        || scope.AllowedProfileIds.Count > 0
        || scope.AllowedResourceIds.Count > 0;

    public static IQueryable<CustomerInvoice> ApplyInvoiceScope(
        this IQueryable<CustomerInvoice> query,
        FinanceDbContext context,
        FinanceScopeQueryFilter scope
    )
    {
        if (scope.FilterBranchId is { } fb && fb != Guid.Empty)
        {
            query = query.Where(e =>
                e.BranchId == fb
                || (
                    e.ScopeLevel == OperationalScopeLevel.Consolidated
                    && context.CustomerInvoiceLines.Any(l =>
                        !l.IsDeleted && l.InvoiceId == e.Id && l.BranchId == fb
                    )
                )
            );
        }

        if (scope.FilterSiteId is { } fs && fs != Guid.Empty)
        {
            query = query.Where(e =>
                e.SiteId == fs
                || (
                    e.ScopeLevel == OperationalScopeLevel.Consolidated
                    && context.CustomerInvoiceLines.Any(l =>
                        !l.IsDeleted && l.InvoiceId == e.Id && l.SiteId == fs
                    )
                )
            );
        }

        if (scope.FilterDepartmentId is { } fd && fd != Guid.Empty)
        {
            query = query.Where(e =>
                e.DepartmentId == fd
                || (
                    e.ScopeLevel == OperationalScopeLevel.Consolidated
                    && context.CustomerInvoiceLines.Any(l =>
                        !l.IsDeleted && l.InvoiceId == e.Id && l.DepartmentId == fd
                    )
                )
            );
        }

        if (scope.FilterProfileId is { } fp && fp != Guid.Empty)
        {
            query = query.Where(e =>
                e.FacilityResourceProfileId == fp
                || (
                    e.ScopeLevel == OperationalScopeLevel.Consolidated
                    && context.CustomerInvoiceLines.Any(l =>
                        !l.IsDeleted && l.InvoiceId == e.Id && l.FacilityResourceProfileId == fp
                    )
                )
            );
        }

        if (scope.IsTenantWide)
            return query;

        if (!scope.HasAnyAllowedCoordinate())
            return query.Where(_ => false);

        var branches = scope.AllowedBranchIds.ToArray();
        var depts = scope.AllowedDepartmentIds.ToArray();
        var sites = scope.AllowedSiteIds.ToArray();
        var profiles = scope.AllowedProfileIds.ToArray();
        var resources = scope.AllowedResourceIds.ToArray();

        var hasBranches = branches.Length > 0;
        var hasDepts = depts.Length > 0;
        var hasSites = sites.Length > 0;
        var hasProfiles = profiles.Length > 0;
        var hasResources = resources.Length > 0;

        var filterBranch = scope.FilterBranchId;
        var filterSite = scope.FilterSiteId;
        var filterDept = scope.FilterDepartmentId;
        var filterProfile = scope.FilterProfileId;

        return query.Where(e =>
            (
                (
                    e.BranchId.HasValue
                    || e.DepartmentId.HasValue
                    || e.SiteId.HasValue
                    || e.FacilityResourceProfileId.HasValue
                    || e.SchedulableResourceId.HasValue
                )
                && (!e.BranchId.HasValue || (hasBranches && branches.Contains(e.BranchId.Value)))
                && (!e.DepartmentId.HasValue || (hasDepts && depts.Contains(e.DepartmentId.Value)))
                && (!e.SiteId.HasValue || (hasSites && sites.Contains(e.SiteId.Value)))
                && (
                    !e.FacilityResourceProfileId.HasValue
                    || (hasProfiles && profiles.Contains(e.FacilityResourceProfileId.Value))
                )
                && (
                    !e.SchedulableResourceId.HasValue
                    || (hasResources && resources.Contains(e.SchedulableResourceId.Value))
                )
            )
            || (
                e.ScopeLevel == OperationalScopeLevel.Consolidated
                && context.CustomerInvoiceLines.Any(l =>
                    !l.IsDeleted
                    && l.InvoiceId == e.Id
                    && (!filterBranch.HasValue || l.BranchId == filterBranch.Value)
                    && (!filterSite.HasValue || l.SiteId == filterSite.Value)
                    && (!filterDept.HasValue || l.DepartmentId == filterDept.Value)
                    && (
                        !filterProfile.HasValue
                        || l.FacilityResourceProfileId == filterProfile.Value
                    )
                    && (
                        l.BranchId.HasValue
                        || l.DepartmentId.HasValue
                        || l.SiteId.HasValue
                        || l.FacilityResourceProfileId.HasValue
                    )
                    && (
                        !l.BranchId.HasValue || (hasBranches && branches.Contains(l.BranchId.Value))
                    )
                    && (
                        !l.DepartmentId.HasValue
                        || (hasDepts && depts.Contains(l.DepartmentId.Value))
                    )
                    && (!l.SiteId.HasValue || (hasSites && sites.Contains(l.SiteId.Value)))
                    && (
                        !l.FacilityResourceProfileId.HasValue
                        || (hasProfiles && profiles.Contains(l.FacilityResourceProfileId.Value))
                    )
                )
            )
        );
    }

    public static IQueryable<CustomerInvoiceLine> ApplyLineScope(
        this IQueryable<CustomerInvoiceLine> query,
        FinanceScopeQueryFilter scope
    )
    {
        if (scope.FilterBranchId is { } fb && fb != Guid.Empty)
            query = query.Where(l => l.BranchId == fb);
        if (scope.FilterSiteId is { } fs && fs != Guid.Empty)
            query = query.Where(l => l.SiteId == fs);
        if (scope.FilterDepartmentId is { } fd && fd != Guid.Empty)
            query = query.Where(l => l.DepartmentId == fd);
        if (scope.FilterProfileId is { } fp && fp != Guid.Empty)
            query = query.Where(l => l.FacilityResourceProfileId == fp);

        if (scope.IsTenantWide)
            return query;

        if (!scope.HasAnyAllowedCoordinate())
            return query.Where(_ => false);

        var branches = scope.AllowedBranchIds.ToArray();
        var depts = scope.AllowedDepartmentIds.ToArray();
        var sites = scope.AllowedSiteIds.ToArray();
        var profiles = scope.AllowedProfileIds.ToArray();

        var hasBranches = branches.Length > 0;
        var hasDepts = depts.Length > 0;
        var hasSites = sites.Length > 0;
        var hasProfiles = profiles.Length > 0;

        return query.Where(l =>
            (
                l.BranchId.HasValue
                || l.DepartmentId.HasValue
                || l.SiteId.HasValue
                || l.FacilityResourceProfileId.HasValue
            )
            && (!l.BranchId.HasValue || (hasBranches && branches.Contains(l.BranchId.Value)))
            && (!l.DepartmentId.HasValue || (hasDepts && depts.Contains(l.DepartmentId.Value)))
            && (!l.SiteId.HasValue || (hasSites && sites.Contains(l.SiteId.Value)))
            && (
                !l.FacilityResourceProfileId.HasValue
                || (hasProfiles && profiles.Contains(l.FacilityResourceProfileId.Value))
            )
        );
    }

    public static IQueryable<RecordedPayment> ApplyPaymentScope(
        this IQueryable<RecordedPayment> query,
        FinanceScopeQueryFilter scope
    )
    {
        if (scope.FilterBranchId is { } fb && fb != Guid.Empty)
            query = query.Where(e => e.BranchId == fb);
        if (scope.FilterSiteId is { } fs && fs != Guid.Empty)
            query = query.Where(e => e.SiteId == fs);
        if (scope.FilterDepartmentId is { } fd && fd != Guid.Empty)
            query = query.Where(e => e.DepartmentId == fd);
        if (scope.FilterProfileId is { } fp && fp != Guid.Empty)
            query = query.Where(e => e.FacilityResourceProfileId == fp);

        if (scope.IsTenantWide)
            return query;

        if (!scope.HasAnyAllowedCoordinate())
            return query.Where(_ => false);

        var branches = scope.AllowedBranchIds.ToArray();
        var depts = scope.AllowedDepartmentIds.ToArray();
        var sites = scope.AllowedSiteIds.ToArray();
        var profiles = scope.AllowedProfileIds.ToArray();
        var resources = scope.AllowedResourceIds.ToArray();

        var hasBranches = branches.Length > 0;
        var hasDepts = depts.Length > 0;
        var hasSites = sites.Length > 0;
        var hasProfiles = profiles.Length > 0;
        var hasResources = resources.Length > 0;

        return query.Where(e =>
            (
                e.BranchId.HasValue
                || e.DepartmentId.HasValue
                || e.SiteId.HasValue
                || e.FacilityResourceProfileId.HasValue
                || e.SchedulableResourceId.HasValue
            )
            && (!e.BranchId.HasValue || (hasBranches && branches.Contains(e.BranchId.Value)))
            && (!e.DepartmentId.HasValue || (hasDepts && depts.Contains(e.DepartmentId.Value)))
            && (!e.SiteId.HasValue || (hasSites && sites.Contains(e.SiteId.Value)))
            && (
                !e.FacilityResourceProfileId.HasValue
                || (hasProfiles && profiles.Contains(e.FacilityResourceProfileId.Value))
            )
            && (
                !e.SchedulableResourceId.HasValue
                || (hasResources && resources.Contains(e.SchedulableResourceId.Value))
            )
        );
    }
}
