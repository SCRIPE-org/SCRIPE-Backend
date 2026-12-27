using System.Collections.ObjectModel;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Finance.Application.Queries;

internal static class FinanceQuerySupport
{
    public const int MaxPayerSortRows = 1000;

    public static bool IsPayerDisplayNameSort(string? sortBy) =>
        string.Equals(sortBy?.Trim(), "payerdisplayname", StringComparison.OrdinalIgnoreCase);

    public static async Task<(
        IReadOnlyList<T> Items,
        IReadOnlyDictionary<Guid, string> DisplayNames
    )> SortWithOptionalBoundedLookupAsync<T>(
        IReadOnlyList<T> pageItems,
        int totalCount,
        int page,
        int pageSize,
        string? sortDirection,
        Func<Task<IReadOnlyList<T>>> fetchBoundedAsync,
        Func<T, Guid> getPayerId,
        Func<T, Guid> getId,
        IContactReader contacts,
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (totalCount > pageItems.Count && totalCount <= MaxPayerSortRows)
        {
            var bounded = await fetchBoundedAsync();
            if (bounded.Count > 0)
            {
                return await SortAndSliceByPayerDisplayNameAsync(
                    bounded,
                    page,
                    pageSize,
                    sortDirection,
                    getPayerId,
                    getId,
                    contacts,
                    tenantId,
                    sliceToPage: true,
                    ct
                );
            }
        }

        return await SortAndSliceByPayerDisplayNameAsync(
            pageItems,
            page,
            pageSize,
            sortDirection,
            getPayerId,
            getId,
            contacts,
            tenantId,
            sliceToPage: false,
            ct
        );
    }

    public static async Task<(
        IReadOnlyList<T> Items,
        IReadOnlyDictionary<Guid, string> DisplayNames
    )> SortAndSliceByPayerDisplayNameAsync<T>(
        IReadOnlyList<T> source,
        int page,
        int pageSize,
        string? sortDirection,
        Func<T, Guid> getPayerId,
        Func<T, Guid> getId,
        IContactReader contacts,
        Guid tenantId,
        bool sliceToPage,
        CancellationToken ct
    )
    {
        var displayNames = await ResolveContactDisplayNamesAsync(
            contacts,
            tenantId,
            source.Select(getPayerId),
            ct
        );
        var descending = !string.Equals(
            sortDirection?.Trim(),
            "asc",
            StringComparison.OrdinalIgnoreCase
        );

        var ordered = descending
            ? source
                .OrderByDescending(
                    item => GetDisplayNameOrDefault(displayNames, getPayerId(item)) ?? string.Empty,
                    StringComparer.OrdinalIgnoreCase
                )
                .ThenBy(getId)
            : source
                .OrderBy(
                    item => GetDisplayNameOrDefault(displayNames, getPayerId(item)) ?? string.Empty,
                    StringComparer.OrdinalIgnoreCase
                )
                .ThenBy(getId);

        if (!sliceToPage)
            return (ordered.ToList(), displayNames);

        var normalizedPage = Math.Max(page, 1);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);
        var paged = ordered
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToList();
        return (paged, displayNames);
    }

    public static async Task<IReadOnlyDictionary<Guid, string>> ResolveContactDisplayNamesAsync(
        IContactReader contacts,
        Guid tenantId,
        IEnumerable<Guid> contactIds,
        CancellationToken ct
    )
    {
        if (tenantId == Guid.Empty)
            return ReadOnlyDictionary<Guid, string>.Empty;

        var distinctIds = contactIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (distinctIds.Length == 0)
            return ReadOnlyDictionary<Guid, string>.Empty;

        return await contacts.GetDisplayNamesByIdsAsync(tenantId, distinctIds, ct)
            ?? ReadOnlyDictionary<Guid, string>.Empty;
    }

    public static async Task<string?> ResolveContactDisplayNameAsync(
        IContactReader contacts,
        Guid tenantId,
        Guid contactId,
        CancellationToken ct
    )
    {
        if (tenantId == Guid.Empty || contactId == Guid.Empty)
            return null;

        var names = await contacts.GetDisplayNamesByIdsAsync(tenantId, [contactId], ct);
        return GetDisplayNameOrDefault(names, contactId);
    }

    public static string? GetDisplayNameOrDefault(
        IReadOnlyDictionary<Guid, string>? names,
        Guid contactId
    ) =>
        contactId != Guid.Empty
        && names is not null
        && names.TryGetValue(contactId, out var displayName)
        && !string.IsNullOrWhiteSpace(displayName)
            ? displayName
            : null;

    public static Result<FinanceListFilters> ResolveFilters(
        string? encryptedReservationId,
        string? encryptedPayerContactId,
        string? encryptedBranchId,
        string? encryptedSiteId,
        string? encryptedDepartmentId,
        IIdEncryptionService ids,
        ILocalizer l
    )
    {
        var reservation = ResolveOptionalId(encryptedReservationId, ids, l);
        if (!reservation.IsSuccess)
            return reservation.Error;
        var payer = ResolveOptionalId(encryptedPayerContactId, ids, l);
        if (!payer.IsSuccess)
            return payer.Error;
        var branch = ResolveOptionalId(encryptedBranchId, ids, l);
        if (!branch.IsSuccess)
            return branch.Error;
        var site = ResolveOptionalId(encryptedSiteId, ids, l);
        if (!site.IsSuccess)
            return site.Error;
        var department = ResolveOptionalId(encryptedDepartmentId, ids, l);
        if (!department.IsSuccess)
            return department.Error;

        return new FinanceListFilters(
            reservation.Value,
            payer.Value,
            branch.Value,
            site.Value,
            department.Value
        );
    }

    public static Result<Guid?> ResolveOptionalId(
        string? encryptedId,
        IIdEncryptionService ids,
        ILocalizer l
    )
    {
        if (string.IsNullOrWhiteSpace(encryptedId))
            return (Guid?)null;

        var id = ids.TryDecrypt(encryptedId);
        return id.HasValue && id.Value != Guid.Empty
            ? id.Value
            : Error.Validation(ErrorCodes.InvalidFormat, l["finance.invalidId"]);
    }

    internal sealed class FinanceListFilters(
        Guid? reservationId,
        Guid? payerContactId,
        Guid? branchId,
        Guid? siteId,
        Guid? departmentId
    )
    {
        public Guid? ReservationId => reservationId;
        public Guid? PayerContactId => payerContactId;
        public Guid? BranchId => branchId;
        public Guid? SiteId => siteId;
        public Guid? DepartmentId => departmentId;
    }
}
