using System.Globalization;
using System.Runtime.CompilerServices;
using Core.Application.DataExchange;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Streaming export query and field projection routines for <see cref="CustomerAccountDataExchangeProvider"/>.
/// </summary>
public sealed partial class CustomerAccountDataExchangeProvider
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
            .CustomerAccounts.AsNoTracking()
            .Where(u => !u.IsDeleted && u.TenantId == query.TenantId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            var canSearchUsername = !restricted.Contains("Username");
            var canSearchEmail = !restricted.Contains("Email");
            var canSearchFirstName = !restricted.Contains("FirstName");
            var canSearchLastName = !restricted.Contains("LastName");

            if (!canSearchUsername && !canSearchEmail && !canSearchFirstName && !canSearchLastName)
                yield break;

            baseQuery = baseQuery.Where(u =>
                (canSearchUsername && u.Username.Contains(s))
                || (canSearchEmail && u.Email != null && u.Email.Contains(s))
                || (canSearchFirstName && u.FirstName != null && u.FirstName.Contains(s))
                || (canSearchLastName && u.LastName != null && u.LastName.Contains(s))
            );
        }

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
                pageQuery = pageQuery.Where(u =>
                    u.CreatedAt < cursorCreated
                    || (u.CreatedAt == cursorCreated && u.Id.CompareTo(cursorId) < 0)
                );
            }

            var take = Math.Min(pageSize, remaining);
            var items = await pageQuery
                .OrderByDescending(u => u.CreatedAt)
                .ThenByDescending(u => u.Id)
                .Take(take)
                .Select(u => new
                {
                    u.Id,
                    u.Username,
                    u.Email,
                    u.FirstName,
                    u.LastName,
                    u.MiddleName,
                    u.PhoneNumber,
                    u.NationalId,
                    u.BirthDate,
                    u.Gender,
                    u.Country,
                    u.Government,
                    u.City,
                    u.IsActive,
                    u.IsEmailVerified,
                    u.IsPhoneVerified,
                    u.IsAccountActivated,
                    u.LastLoginAt,
                    u.CreatedAt,
                    u.ModifiedAt,
                })
                .ToListAsync(ct);

            if (items.Count == 0)
                yield break;

            foreach (var u in items)
            {
                var row = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "Id",
                    u.Id.ToString()
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "Username",
                    u.Username
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "Email",
                    u.Email
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "FirstName",
                    u.FirstName
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "LastName",
                    u.LastName
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "MiddleName",
                    u.MiddleName
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "PhoneNumber",
                    u.PhoneNumber
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "NationalId",
                    u.NationalId
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "BirthDate",
                    u.BirthDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "Gender",
                    IdentityDataExchangeHelpers.FormatGender(u.Gender)
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "Country",
                    u.Country
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "Government",
                    u.Government
                );
                IdentityDataExchangeHelpers.TryAddColumn(row, selected, restricted, "City", u.City);
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "IsActive",
                    u.IsActive ? "true" : "false"
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "IsEmailVerified",
                    u.IsEmailVerified ? "true" : "false"
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "IsPhoneVerified",
                    u.IsPhoneVerified ? "true" : "false"
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "IsAccountActivated",
                    u.IsAccountActivated ? "true" : "false"
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "LastLoginAt",
                    IdentityDataExchangeHelpers.FormatUtcTimestamp(u.LastLoginAt)
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "CreatedAt",
                    IdentityDataExchangeHelpers.FormatUtcTimestamp(u.CreatedAt)
                );
                IdentityDataExchangeHelpers.TryAddColumn(
                    row,
                    selected,
                    restricted,
                    "UpdatedAt",
                    IdentityDataExchangeHelpers.FormatUtcTimestamp(u.ModifiedAt ?? u.CreatedAt)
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
