using Core.Application.DataExchange;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Quota usage counting and pre-flight row validation routines for <see cref="AdminDataExchangeProvider"/>.
/// </summary>
public sealed partial class AdminDataExchangeProvider
{
    /// <inheritdoc />
    public ValueTask<int> GetCurrentUsageCountAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) => new(db.Admins.AsNoTracking().CountAsync(a => !a.IsDeleted && a.TenantId == tenantId, ct));

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context
    )
    {
        var errs = new List<DataExchangeRowValidationError>();

        foreach (var mappedKey in row.Values.Keys)
        {
            if (IdentityDataExchangeHelpers.BlockedSensitiveColumnNames.Contains(mappedKey))
            {
                errs.Add(
                    IdentityDataExchangeHelpers.Error(
                        row,
                        mappedKey,
                        "SENSITIVE_COLUMN_FORBIDDEN",
                        $"Column '{mappedKey}' contains protected security state and cannot be imported."
                    )
                );
            }
        }

        var username = IdentityDataExchangeHelpers.GetValue(row.Values, "Username");
        var email = IdentityDataExchangeHelpers.GetValue(row.Values, "Email");
        var idStr = IdentityDataExchangeHelpers.GetValue(row.Values, "Id");

        if (!string.IsNullOrWhiteSpace(username) && username.Length > 100)
            errs.Add(
                IdentityDataExchangeHelpers.Error(
                    row,
                    "Username",
                    "MAX_LENGTH_EXCEEDED",
                    "Username exceeds maximum length of 100 characters."
                )
            );

        if (context.Mode == DataExchangeImportMode.Insert)
        {
            if (string.IsNullOrWhiteSpace(username))
                errs.Add(
                    IdentityDataExchangeHelpers.Error(
                        row,
                        "Username",
                        "REQUIRED_FIELD",
                        "Username is required when creating an administrator."
                    )
                );
            if (string.IsNullOrWhiteSpace(email))
                errs.Add(
                    IdentityDataExchangeHelpers.Error(
                        row,
                        "Email",
                        "REQUIRED_FIELD",
                        "Email is required when creating an administrator."
                    )
                );
        }
        else if (
            context.Mode == DataExchangeImportMode.Update
            && string.IsNullOrWhiteSpace(username)
            && string.IsNullOrWhiteSpace(email)
            && string.IsNullOrWhiteSpace(row.ExternalKey)
            && string.IsNullOrWhiteSpace(idStr)
        )
        {
            errs.Add(
                IdentityDataExchangeHelpers.Error(
                    row,
                    "Email",
                    "MISSING_MATCH_KEY",
                    "Update mode requires Email, Username, ExternalKey, or Id."
                )
            );
        }

        if (
            !string.IsNullOrWhiteSpace(email)
            && !IdentityDataExchangeHelpers.IsValidEmail(email, 200)
        )
            errs.Add(
                IdentityDataExchangeHelpers.Error(
                    row,
                    "Email",
                    "INVALID_EMAIL",
                    $"Email '{email}' is invalid."
                )
            );

        if (
            IdentityDataExchangeHelpers.GetValue(row.Values, "PhoneNumber") is { } phoneStr
            && !IdentityDataExchangeHelpers.TryValidatePhoneNumber(
                phoneStr,
                20,
                out var phoneErrCode,
                out var phoneErrMsg
            )
        )
        {
            errs.Add(
                IdentityDataExchangeHelpers.Error(row, "PhoneNumber", phoneErrCode, phoneErrMsg)
            );
        }

        if (
            IdentityDataExchangeHelpers.GetValue(row.Values, "IsActive") is { } activeStr
            && !IdentityDataExchangeHelpers.TryParseBool(activeStr, out _)
        )
        {
            errs.Add(
                IdentityDataExchangeHelpers.Error(
                    row,
                    "IsActive",
                    "INVALID_BOOLEAN",
                    $"'{activeStr}' is not a valid boolean for IsActive."
                )
            );
        }

        if (
            IdentityDataExchangeHelpers.GetValue(row.Values, "IsAvailableForOperations")
                is { } availableStr
            && !IdentityDataExchangeHelpers.TryParseBool(availableStr, out _)
        )
        {
            errs.Add(
                IdentityDataExchangeHelpers.Error(
                    row,
                    "IsAvailableForOperations",
                    "INVALID_BOOLEAN",
                    $"'{availableStr}' is not a valid boolean for IsAvailableForOperations."
                )
            );
        }

        return ValueTask.FromResult<IReadOnlyList<DataExchangeRowValidationError>>(errs);
    }
}
