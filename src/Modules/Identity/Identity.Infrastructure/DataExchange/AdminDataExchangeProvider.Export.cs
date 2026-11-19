using System.Runtime.CompilerServices;
using Core.Application.DataExchange;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Streaming export query and field projection routines for <see cref="AdminDataExchangeProvider"/>.
/// </summary>
public sealed partial class AdminDataExchangeProvider
{
    /// <inheritdoc />
    public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
        DataExchangeExportQuery query,
        [EnumeratorCancellation] CancellationToken ct = default
    )
    {
        const int pageSize = 1000;
        var selected = IdentityDataExchangeHelpers.NormalizeSelectedColumns(query.SelectedColumns);
        var restricted = query.RestrictedFields;
        var maxRows = Math.Clamp(query.MaxRows, 1, 50_000);

        var baseQuery = db
            .Admins.AsNoTracking()
            .Where(a => !a.IsDeleted && a.TenantId == query.TenantId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            var canSearchUsername = !restricted.Contains("Username");
            var canSearchEmail = !restricted.Contains("Email");
            var canSearchFirstName = !restricted.Contains("FirstName");
            var canSearchLastName = !restricted.Contains("LastName");

            if (!canSearchUsername && !canSearchEmail && !canSearchFirstName && !canSearchLastName)
                yield break;

            baseQuery = baseQuery.Where(a =>
                (canSearchUsername && a.Username.Contains(s))
                || (canSearchEmail && a.Email.Contains(s))
                || (canSearchFirstName && a.FirstName != null && a.FirstName.Contains(s))
                || (canSearchLastName && a.LastName != null && a.LastName.Contains(s))
            );
        }

        var includeRoles =
            (selected is null || selected.Contains("RoleCodes"))
            && !restricted.Contains("RoleCodes");
        var includeGroups =
            (selected is null || selected.Contains("UserGroupCodes"))
            && !restricted.Contains("UserGroupCodes");

        var remaining = maxRows;
        DateTime? lastCreatedAt = null;
        Guid? lastId = null;

        while (remaining > 0)
        {
            var pageQuery = baseQuery;
            if (lastCreatedAt.HasValue && lastId.HasValue)
            {
                var cursorCreated = lastCreatedAt.Value;
                var cursorId = lastId.Value;
                pageQuery = pageQuery.Where(a =>
                    a.CreatedAt < cursorCreated
                    || (a.CreatedAt == cursorCreated && a.Id.CompareTo(cursorId) < 0)
                );
            }

            var take = Math.Min(pageSize, remaining);
            var items = await pageQuery
                .OrderByDescending(a => a.CreatedAt)
                .ThenByDescending(a => a.Id)
                .Take(take)
                .Select(a => new
                {
                    a.Id,
                    a.Username,
                    a.Email,
                    a.FirstName,
                    a.LastName,
                    a.PhoneNumber,
                    a.StaffCode,
                    a.Bio,
                    a.ClubAffiliation,
                    a.ActiveBranchName,
                    a.IsAvailableForOperations,
                    a.Notes,
                    a.IsActive,
                    a.IsAccountActivated,
                    a.LastLoginAt,
                    a.CreatedAt,
                    a.ModifiedAt,
                })
                .ToListAsync(ct);

            if (items.Count == 0)
                yield break;

            var adminIds = items.Select(a => a.Id).ToList();

            var rolesByAdminId = new Dictionary<Guid, string>();
            if (includeRoles)
            {
                var roleRows = new List<(Guid AdminId, string Code)>();
                foreach (var idBatch in adminIds.Chunk(200))
                {
                    var batchRoles = await db
                        .AdminRoles.AsNoTracking()
                        .Where(ar =>
                            !ar.IsDeleted
                            && ar.IsActive
                            && idBatch.Contains(ar.AdminId)
                            && ar.Role != null
                            && !ar.Role.IsDeleted
                        )
                        .Select(ar => new { ar.AdminId, ar.Role.Code })
                        .ToListAsync(ct);
                    roleRows.AddRange(batchRoles.Select(x => (x.AdminId, x.Code)));
                }

                foreach (var grp in roleRows.GroupBy(x => x.AdminId))
                    rolesByAdminId[grp.Key] = string.Join(",", grp.Select(x => x.Code));
            }

            var groupsByAdminId = new Dictionary<Guid, string>();
            if (includeGroups)
            {
                var groupRows = new List<(Guid AdminId, string Code)>();
                foreach (var idBatch in adminIds.Chunk(200))
                {
                    var batchGroups = await db
                        .AdminUserGroups.AsNoTracking()
                        .Where(aug =>
                            !aug.IsDeleted
                            && aug.IsActive
                            && idBatch.Contains(aug.AdminId)
                            && aug.UserGroup != null
                            && !aug.UserGroup.IsDeleted
                            && aug.UserGroup.IsActive
                        )
                        .Select(aug => new { aug.AdminId, aug.UserGroup.Code })
                        .ToListAsync(ct);
                    groupRows.AddRange(batchGroups.Select(x => (x.AdminId, x.Code)));
                }

                foreach (var grp in groupRows.GroupBy(x => x.AdminId))
                    groupsByAdminId[grp.Key] = string.Join(",", grp.Select(x => x.Code));
            }

            foreach (var a in items)
            {
                var roles = rolesByAdminId.GetValueOrDefault(a.Id, string.Empty);
                var userGroups = groupsByAdminId.GetValueOrDefault(a.Id, string.Empty);
                var row = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "Id",
                    a.Id.ToString()
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "Username",
                    a.Username
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "Email",
                    a.Email
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "FirstName",
                    a.FirstName
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "LastName",
                    a.LastName
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "PhoneNumber",
                    a.PhoneNumber
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "RoleCodes",
                    roles
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "UserGroupCodes",
                    userGroups
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "StaffCode",
                    a.StaffCode
                );
                IdentityDataExchangeHelpers.TryAddColumn(row, selected, restricted, "Bio", a.Bio);
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "ClubAffiliation",
                    a.ClubAffiliation
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "ActiveBranchName",
                    a.ActiveBranchName
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "IsAvailableForOperations",
                    a.IsAvailableForOperations ? "true" : "false"
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "Notes",
                    a.Notes
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "IsActive",
                    a.IsActive ? "true" : "false"
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "IsAccountActivated",
                    a.IsAccountActivated ? "true" : "false"
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "LastLoginAt",
                    IdentityDataExchangeHelpers.FormatUtcTimestamp(a.LastLoginAt)
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "CreatedAt",
                    IdentityDataExchangeHelpers.FormatUtcTimestamp(a.CreatedAt)
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "UpdatedAt",
                    IdentityDataExchangeHelpers.FormatUtcTimestamp(a.ModifiedAt ?? a.CreatedAt)
                );
                yield return row;
            }

            remaining -= items.Count;
            if (items.Count < take)
                yield break;

            var tail = items[^1];
            lastCreatedAt = tail.CreatedAt;
            lastId = tail.Id;
        }
    }
}
