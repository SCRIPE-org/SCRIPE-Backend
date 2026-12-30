using Core.Application.DataExchange;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Quota usage counting and pre-flight row validation routines for <see cref="CustomerAccountDataExchangeProvider"/>.
/// </summary>
public sealed partial class CustomerAccountDataExchangeProvider
{
    /// <inheritdoc />
    public ValueTask<int> GetCurrentUsageCountAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) =>
        new(
            db.CustomerAccounts.IgnoreQueryFilters()
                .AsNoTracking()
                .CountAsync(u => !u.IsDeleted && u.TenantId == tenantId, ct)
        );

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
                errs.Add(
                    IdentityDataExchangeHelpers.Error(
                        row,
                        mappedKey,
                        "SENSITIVE_COLUMN_FORBIDDEN",
                        $"Column '{mappedKey}' contains protected security state and cannot be imported."
                    )
                );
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
                        "Username is required when creating a customer account."
                    )
                );
            if (
                context.OnboardingMode
                    == DataExchangeIdentityOnboardingMode.ThrottledActivationEmails
                && string.IsNullOrWhiteSpace(email)
            )
                errs.Add(
                    IdentityDataExchangeHelpers.Error(
                        row,
                        "Email",
                        "REQUIRED_FIELD",
                        "Email is required when OnboardingMode is ThrottledActivationEmails."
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
                    "Username",
                    "MISSING_MATCH_KEY",
                    "Update mode requires Username, Email, ExternalKey, or Id."
                )
            );
        }

        if (
            !string.IsNullOrWhiteSpace(email)
            && !IdentityDataExchangeHelpers.IsValidEmail(email, 100)
        )
            errs.Add(
                IdentityDataExchangeHelpers.Error(
                    row,
                    "Email",
                    "INVALID_EMAIL",
                    $"Email '{email}' is invalid or exceeds 100 characters."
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
            IdentityDataExchangeHelpers.GetValue(row.Values, "BirthDate") is { } birthStr
            && !IdentityDataExchangeHelpers.TryParseUtcDateTime(birthStr, context.TimeZoneId, out _)
        )
        {
            errs.Add(
                IdentityDataExchangeHelpers.Error(
                    row,
                    "BirthDate",
                    "INVALID_DATE",
                    $"'{birthStr}' is not a valid BirthDate."
                )
            );
        }

        if (
            IdentityDataExchangeHelpers.GetValue(row.Values, "Gender") is { } genderStr
            && !IdentityDataExchangeHelpers.TryParseGender(genderStr, out _)
        )
        {
            errs.Add(
                IdentityDataExchangeHelpers.Error(
                    row,
                    "Gender",
                    "INVALID_ENUM",
                    $"'{genderStr}' is not a valid Gender. Allowed: Male, Female, Other, PreferNotToSay."
                )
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

        return ValueTask.FromResult<IReadOnlyList<DataExchangeRowValidationError>>(errs);
    }
}
