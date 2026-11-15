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
        var selected = IdentityDataExchangeHelpers.NormalizeSelectedColumns(query.SelectedColumns);
        var q = db.Admins.AsNoTracking()
            .Where(a => !a.IsDeleted && a.TenantId == query.TenantId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(a =>
                a.Username.Contains(s)
                || a.Email.Contains(s)
                || (a.FirstName != null && a.FirstName.Contains(s))
                || (a.LastName != null && a.LastName.Contains(s))
            );
        }

        var items = await q
            .OrderByDescending(a => a.CreatedAt)
            .Take(Math.Clamp(query.MaxRows, 1, 50_000))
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
        var includeRoles = selected is null || selected.Contains("RoleCodes");
        var includeGroups = selected is null || selected.Contains("UserGroupCodes");

        var rolesByAdminId = new Dictionary<Guid, string>();
        if (includeRoles)
        {
            var roleRows = new List<(Guid AdminId, string Code)>();
            foreach (var idBatch in adminIds.Chunk(500))
            {
                var batchRoles = await db.AdminRoles.AsNoTracking()
                    .Where(ar => !ar.IsDeleted && ar.IsActive && idBatch.Contains(ar.AdminId) && ar.Role != null)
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
            foreach (var idBatch in adminIds.Chunk(500))
            {
                var batchGroups = await db.AdminUserGroups.AsNoTracking()
                    .Where(aug => !aug.IsDeleted && aug.IsActive && idBatch.Contains(aug.AdminId) && aug.UserGroup != null && !aug.UserGroup.IsDeleted && aug.UserGroup.IsActive)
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
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "Id", a.Id.ToString());
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "Username", a.Username);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "Email", a.Email);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "FirstName", a.FirstName);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "LastName", a.LastName);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "PhoneNumber", a.PhoneNumber);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "RoleCodes", roles);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "UserGroupCodes", userGroups);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "StaffCode", a.StaffCode);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "Bio", a.Bio);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "ClubAffiliation", a.ClubAffiliation);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "ActiveBranchName", a.ActiveBranchName);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "IsAvailableForOperations", a.IsAvailableForOperations ? "true" : "false");
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "Notes", a.Notes);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "IsActive", a.IsActive ? "true" : "false");
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "IsAccountActivated", a.IsAccountActivated ? "true" : "false");
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "LastLoginAt", IdentityDataExchangeHelpers.FormatUtcTimestamp(a.LastLoginAt));
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "CreatedAt", IdentityDataExchangeHelpers.FormatUtcTimestamp(a.CreatedAt));
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "UpdatedAt", IdentityDataExchangeHelpers.FormatUtcTimestamp(a.ModifiedAt ?? a.CreatedAt));
            yield return row;
        }
    }
}
