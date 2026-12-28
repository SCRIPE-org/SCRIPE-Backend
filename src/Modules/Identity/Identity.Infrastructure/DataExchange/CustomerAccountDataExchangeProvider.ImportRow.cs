using Core.Application.DataExchange;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Per-row import validation, matching, and dispatch orchestration for <see cref="CustomerAccountDataExchangeProvider"/>.
/// </summary>
public sealed partial class CustomerAccountDataExchangeProvider
{
    private async Task<DataExchangeRowOutcome> ProcessImportRowAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        ICollection<CollidingCustomerAccountProjection> collidingCustomerAccounts,
        IReadOnlyDictionary<Guid, CustomerAccount> byId,
        IDictionary<string, CustomerAccount> byUsername,
        IDictionary<string, CustomerAccount> byEmail,
        ICollection<DataExchangeGeneratedCredential> credentials,
        ICollection<(
            Guid CustomerAccountId,
            string Email,
            string Username,
            string RawToken
        )> pendingInviteEmails
    )
    {
        var sensitiveHit = row.Values.Keys.FirstOrDefault(k =>
            IdentityDataExchangeHelpers.BlockedSensitiveColumnNames.Contains(k)
        );
        if (sensitiveHit is not null)
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "SENSITIVE_COLUMN_FORBIDDEN",
                sensitiveHit,
                $"Forbidden sensitive column '{sensitiveHit}'."
            );

        var username = IdentityDataExchangeHelpers.GetValue(row.Values, "Username");
        if (!string.IsNullOrWhiteSpace(username) && username.Length > 100)
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "MAX_LENGTH_EXCEEDED",
                "Username",
                "Username exceeds maximum length of 100 characters."
            );

        var rawEmail = IdentityDataExchangeHelpers.GetValue(row.Values, "Email");
        if (
            !string.IsNullOrWhiteSpace(rawEmail)
            && !IdentityDataExchangeHelpers.IsValidEmail(rawEmail, 100)
        )
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "INVALID_EMAIL",
                "Email",
                $"Email '{rawEmail}' is invalid or exceeds 100 characters."
            );
        var email = IdentityDataExchangeHelpers.NormalizeEmail(rawEmail);

        var rawPhone = IdentityDataExchangeHelpers.GetValue(row.Values, "PhoneNumber");
        if (
            !IdentityDataExchangeHelpers.TryValidatePhoneNumber(
                rawPhone,
                20,
                out var phoneErrCode,
                out var phoneErrMsg
            )
        )
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                phoneErrCode,
                "PhoneNumber",
                phoneErrMsg
            );
        var phoneNumber = IdentityDataExchangeHelpers.NormalizePhone(rawPhone);

        CustomerAccount? existing = null;
        if (
            IdentityDataExchangeHelpers.TryResolveTargetId(row) is { } targetId
            && byId.TryGetValue(targetId, out var foundById)
        )
            existing = foundById;
        else if (
            username is not null
            && byUsername.TryGetValue(username.ToLowerInvariant(), out var foundByUsername)
        )
            existing = foundByUsername;
        else if (email is not null && byEmail.TryGetValue(email, out var foundByEmail))
            existing = foundByEmail;

        if (context.Mode == DataExchangeImportMode.Insert && existing is not null)
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "DUPLICATE_NATURAL_KEY",
                "Username",
                "A customer account with this username or email already exists."
            );
        if (context.Mode == DataExchangeImportMode.Update && existing is null)
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "RECORD_NOT_FOUND",
                "Username",
                "Matching tenant customer account was not found for Update mode."
            );

        DateTime? birthDate = null;
        if (IdentityDataExchangeHelpers.GetValue(row.Values, "BirthDate") is { } birthStr)
        {
            if (
                !IdentityDataExchangeHelpers.TryParseUtcDateTime(
                    birthStr,
                    context.TimeZoneId,
                    out var parsedDob
                )
            )
                return new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "INVALID_DATE",
                    "BirthDate",
                    $"'{birthStr}' is not a valid BirthDate."
                );

            birthDate = parsedDob;
        }

        var rawGender = IdentityDataExchangeHelpers.GetValue(row.Values, "Gender");
        if (!IdentityDataExchangeHelpers.TryParseGender(rawGender, out var parsedGender))
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "INVALID_ENUM",
                "Gender",
                $"'{rawGender}' is not a valid Gender."
            );

        bool? parsedActive = null;
        if (IdentityDataExchangeHelpers.GetValue(row.Values, "IsActive") is { } activeStr)
        {
            if (!IdentityDataExchangeHelpers.TryParseBool(activeStr, out var aVal))
                return new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "INVALID_BOOLEAN",
                    "IsActive",
                    $"'{activeStr}' is not a valid boolean for IsActive."
                );

            parsedActive = aVal;
        }

        if (existing is null)
        {
            return await CreateCustomerAccountFromRowAsync(
                row,
                context,
                username,
                email,
                phoneNumber,
                birthDate,
                parsedGender,
                parsedActive,
                collidingCustomerAccounts,
                byUsername,
                byEmail,
                credentials,
                pendingInviteEmails
            );
        }

        return UpdateCustomerAccountFromRow(
            existing,
            row,
            context,
            phoneNumber,
            birthDate,
            parsedGender,
            parsedActive
        );
    }
}
