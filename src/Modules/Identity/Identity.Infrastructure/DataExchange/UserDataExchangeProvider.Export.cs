using System.Globalization;
using System.Runtime.CompilerServices;
using Core.Application.DataExchange;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Streaming export query and field projection routines for <see cref="UserDataExchangeProvider"/>.
/// </summary>
public sealed partial class UserDataExchangeProvider
{
    /// <inheritdoc />
    public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
        DataExchangeExportQuery query,
        [EnumeratorCancellation] CancellationToken ct = default
    )
    {
        var selected = IdentityDataExchangeHelpers.NormalizeSelectedColumns(query.SelectedColumns);
        var q = db.Users.AsNoTracking().Where(u => !u.IsDeleted && u.TenantId == query.TenantId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(u =>
                u.Username.Contains(s)
                || (u.Email != null && u.Email.Contains(s))
                || (u.FirstName != null && u.FirstName.Contains(s))
                || (u.LastName != null && u.LastName.Contains(s))
            );
        }

        var items = await q
            .OrderByDescending(u => u.CreatedAt)
            .Take(Math.Clamp(query.MaxRows, 1, 50_000))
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

        foreach (var u in items)
        {
            var row = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "Id", u.Id.ToString());
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "Username", u.Username);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "Email", u.Email);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "FirstName", u.FirstName);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "LastName", u.LastName);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "MiddleName", u.MiddleName);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "PhoneNumber", u.PhoneNumber);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "NationalId", u.NationalId);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "BirthDate", u.BirthDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "Gender", IdentityDataExchangeHelpers.FormatGender(u.Gender));
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "Country", u.Country);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "Government", u.Government);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "City", u.City);
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "IsActive", u.IsActive ? "true" : "false");
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "IsEmailVerified", u.IsEmailVerified ? "true" : "false");
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "IsPhoneVerified", u.IsPhoneVerified ? "true" : "false");
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "IsAccountActivated", u.IsAccountActivated ? "true" : "false");
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "LastLoginAt", IdentityDataExchangeHelpers.FormatUtcTimestamp(u.LastLoginAt));
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "CreatedAt", IdentityDataExchangeHelpers.FormatUtcTimestamp(u.CreatedAt));
            IdentityDataExchangeHelpers.TryAddColumn(row, selected, query.RestrictedFields, "UpdatedAt", IdentityDataExchangeHelpers.FormatUtcTimestamp(u.ModifiedAt ?? u.CreatedAt));
            yield return row;
        }
    }
}
