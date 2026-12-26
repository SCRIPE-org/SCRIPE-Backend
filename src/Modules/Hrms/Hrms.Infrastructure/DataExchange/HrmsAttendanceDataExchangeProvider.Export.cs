using System.Globalization;
using System.Runtime.CompilerServices;
using Core.Application.DataExchange;
using Hrms.Application.Services;
using Hrms.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.DataExchange;

/// <summary>
/// Streaming export implementation for <see cref="HrmsAttendanceDataExchangeProvider"/>.
/// </summary>
public sealed partial class HrmsAttendanceDataExchangeProvider
{
    public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
        DataExchangeExportQuery query,
        [EnumeratorCancellation] CancellationToken ct = default
    )
    {
        if (
            query.TenantId == Guid.Empty
            || currentUser is null
            || !currentUser.IsAuthenticated
            || scopeResolver is null
            || HrmsBranchScopeHelper.VerifyTenantOwnership(currentUser, query.TenantId) is not null
        )
        {
            yield break;
        }

        var selected = query.SelectedColumns is { Count: > 0 }
            ? new HashSet<string>(query.SelectedColumns, StringComparer.OrdinalIgnoreCase)
            : null;

        var restricted = new HashSet<string>(
            query.RestrictedFields,
            StringComparer.OrdinalIgnoreCase
        );
        if (restrictedFieldsResolver is not null && !currentUser.IsSystemProtectedAdmin)
        {
            foreach (
                var f in await restrictedFieldsResolver.GetRestrictedFieldsAsync(
                    AttendanceResource,
                    ct
                )
            )
            {
                restricted.Add(f);
            }
        }

        var isTenantWide = await HrmsBranchScopeHelper.HasTenantWideScopeAsync(
            scopeResolver,
            currentUser,
            ct,
            query.TenantId
        );

        HashSet<Guid>? allowedBranches = null;
        if (!isTenantWide)
        {
            var distinctBranches = await db
                .StaffMembers.AsNoTracking()
                .Where(s =>
                    !s.IsDeleted
                    && s.TenantId == query.TenantId
                    && s.HomeBranchId.HasValue
                    && s.HomeBranchId.Value != Guid.Empty
                )
                .Select(s => s.HomeBranchId!.Value)
                .Distinct()
                .ToListAsync(ct);

            if (distinctBranches.Count == 0)
                yield break;

            allowedBranches = (
                await scopeResolver.GetAccessibleBranchIdsAsync(
                    query.TenantId,
                    distinctBranches,
                    HrmsBranchScopeHelper.BranchOverridePermission,
                    ct
                )
            ).ToHashSet();

            if (allowedBranches.Count == 0)
                yield break;
        }

        var baseQuery = db
            .AttendanceRecords.AsNoTracking()
            .Include(r => r.StaffMember)
            .Include(r => r.ShiftTemplate)
            .Where(r => !r.IsDeleted && r.TenantId == query.TenantId);

        if (allowedBranches is not null)
        {
            baseQuery = baseQuery.Where(r =>
                r.StaffMember != null
                && r.StaffMember.HomeBranchId.HasValue
                && allowedBranches.Contains(r.StaffMember.HomeBranchId.Value)
            );
        }

        if (query.Filters is { Count: > 0 })
        {
            if (TryGetFilterDate(query.Filters, "startDate", "fromDate", out var startDate))
            {
                baseQuery = baseQuery.Where(r => r.Date >= startDate);
            }

            if (TryGetFilterDate(query.Filters, "endDate", "toDate", out var endDate))
            {
                baseQuery = baseQuery.Where(r => r.Date <= endDate);
            }

            if (
                query.Filters.TryGetValue("employeeCode", out var empFilter)
                && !string.IsNullOrWhiteSpace(empFilter)
                && !restricted.Contains("EmployeeCode")
            )
            {
                var trimmedCode = empFilter.Trim().ToLowerInvariant();
                baseQuery = baseQuery.Where(r =>
                    r.StaffMember != null && r.StaffMember.EmployeeCode.ToLower() == trimmedCode
                );
            }

            if (
                query.Filters.TryGetValue("status", out var statusFilter)
                && !string.IsNullOrWhiteSpace(statusFilter)
                && Enum.TryParse<AttendanceStatus>(
                    statusFilter.Trim(),
                    ignoreCase: true,
                    out var parsedStatus
                )
            )
            {
                baseQuery = baseQuery.Where(r => r.Status == parsedStatus);
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            var canSearchCode = !restricted.Contains("EmployeeCode");
            var canSearchName = !restricted.Contains("StaffMemberName");
            var canSearchKey = !restricted.Contains("ExternalRowKey");

            if (!canSearchCode && !canSearchName && !canSearchKey)
                yield break;

            baseQuery = baseQuery.Where(r =>
                (
                    canSearchCode
                    && r.StaffMember != null
                    && r.StaffMember.EmployeeCode.Contains(search)
                )
                || (
                    canSearchName
                    && r.StaffMember != null
                    && (
                        (r.StaffMember.FullName != null && r.StaffMember.FullName.Contains(search))
                        || r.StaffMember.FirstName.Contains(search)
                        || r.StaffMember.LastName.Contains(search)
                    )
                )
                || (canSearchKey && r.ExternalRowKey != null && r.ExternalRowKey.Contains(search))
            );
        }

        var remaining = Math.Max(1, query.MaxRows);
        const int pageSize = 1000;
        DateOnly? lastDate = null;
        Guid? lastId = null;

        while (remaining > 0)
        {
            var take = Math.Min(pageSize, remaining);
            var pageQuery = baseQuery;

            if (lastDate.HasValue && lastId.HasValue)
            {
                var cursorDate = lastDate.Value;
                var cursorId = lastId.Value;
                pageQuery = pageQuery.Where(r =>
                    r.Date < cursorDate || (r.Date == cursorDate && r.Id.CompareTo(cursorId) > 0)
                );
            }

            var page = await pageQuery
                .OrderByDescending(r => r.Date)
                .ThenBy(r => r.Id)
                .Take(take)
                .ToListAsync(ct);

            if (page.Count == 0)
                yield break;

            foreach (var r in page)
            {
                var row = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

                var includeId =
                    (selected is null || selected.Contains("Id")) && !restricted.Contains("Id");
                if (
                    !includeId
                    && selected is not null
                    && selected.Any(c => c.StartsWith("cf:", StringComparison.OrdinalIgnoreCase))
                )
                {
                    row[DataExchangeInternalKeys.TransientEntityId] = r.Id.ToString("D");
                }

                if (includeId)
                {
                    row["Id"] = idEncryption is not null
                        ? idEncryption.Encrypt(r.Id)
                        : r.Id.ToString();
                }

                TryAdd(row, selected, restricted, "EmployeeCode", r.StaffMember?.EmployeeCode);
                TryAdd(row, selected, restricted, "StaffMemberName", r.StaffMember?.DisplayName);
                TryAdd(
                    row,
                    selected,
                    restricted,
                    "Date",
                    r.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                );
                TryAdd(
                    row,
                    selected,
                    restricted,
                    "CheckInTime",
                    HrmsAttendanceDataExchangeHelpers.FormatUtcTimestamp(r.CheckInTime)
                );
                TryAdd(
                    row,
                    selected,
                    restricted,
                    "CheckOutTime",
                    HrmsAttendanceDataExchangeHelpers.FormatUtcTimestamp(r.CheckOutTime)
                );
                TryAdd(row, selected, restricted, "Timezone", r.Timezone);
                TryAdd(row, selected, restricted, "ShiftCode", r.ShiftTemplate?.Code);
                TryAdd(row, selected, restricted, "ExternalRowKey", r.ExternalRowKey);
                TryAdd(row, selected, restricted, "Notes", r.Notes);
                TryAdd(row, selected, restricted, "Status", r.Status.ToString());
                TryAdd(
                    row,
                    selected,
                    restricted,
                    "TotalWorkedHours",
                    r.TotalWorkedHours.ToString("F2", CultureInfo.InvariantCulture)
                );
                TryAdd(
                    row,
                    selected,
                    restricted,
                    "LateMinutes",
                    r.LateMinutes.ToString(CultureInfo.InvariantCulture)
                );
                TryAdd(
                    row,
                    selected,
                    restricted,
                    "EarlyDepartureMinutes",
                    r.EarlyDepartureMinutes.ToString(CultureInfo.InvariantCulture)
                );
                TryAdd(
                    row,
                    selected,
                    restricted,
                    "RecordedOvertimeMinutes",
                    r.RecordedOvertimeMinutes.ToString(CultureInfo.InvariantCulture)
                );
                TryAdd(row, selected, restricted, "Source", r.Source.ToString());
                TryAdd(
                    row,
                    selected,
                    restricted,
                    "IsManuallyCorrected",
                    r.IsManuallyCorrected ? "true" : "false"
                );
                TryAdd(
                    row,
                    selected,
                    restricted,
                    "CreatedAt",
                    HrmsAttendanceDataExchangeHelpers.FormatUtcTimestamp(r.CreatedAt)
                );
                TryAdd(
                    row,
                    selected,
                    restricted,
                    "UpdatedAt",
                    HrmsAttendanceDataExchangeHelpers.FormatUtcTimestamp(
                        r.ModifiedAt ?? r.CreatedAt
                    )
                );

                yield return row;
            }

            remaining -= page.Count;
            if (page.Count < take)
                yield break;

            var last = page[^1];
            lastDate = last.Date;
            lastId = last.Id;
        }
    }

    private static bool TryGetFilterDate(
        IReadOnlyDictionary<string, string> filters,
        string primaryKey,
        string fallbackKey,
        out DateOnly date
    )
    {
        date = default;
        if (
            (!filters.TryGetValue(primaryKey, out var raw) || string.IsNullOrWhiteSpace(raw))
            && (!filters.TryGetValue(fallbackKey, out raw) || string.IsNullOrWhiteSpace(raw))
        )
        {
            return false;
        }

        return DateOnly.TryParse(raw.Trim(), CultureInfo.InvariantCulture, out date);
    }

    private static void TryAdd(
        IDictionary<string, string?> row,
        IReadOnlySet<string>? selected,
        IReadOnlySet<string> restricted,
        string key,
        string? value
    )
    {
        if (restricted.Contains(key))
            return;
        if (selected is not null && !selected.Contains(key))
            return;

        row[key] = value is null ? null : CsvFormulaGuard.Neutralize(value);
    }
}
