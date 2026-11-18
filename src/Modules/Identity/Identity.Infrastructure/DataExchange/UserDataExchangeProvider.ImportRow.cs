using Core.Application.DataExchange;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Row validation and user entity mutation routines for <see cref="UserDataExchangeProvider"/>.
/// </summary>
public sealed partial class UserDataExchangeProvider
{
    private async Task<DataExchangeRowOutcome> ProcessImportRowAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        ICollection<CollidingUserProjection> collidingUsers,
        IReadOnlyDictionary<Guid, User> byId,
        IDictionary<string, User> byUsername,
        IDictionary<string, User> byEmail,
        ICollection<DataExchangeGeneratedCredential> credentials,
        ICollection<(Guid UserId, string Email, string Username, string RawToken)> pendingInviteEmails
    )
    {
        var sensitiveHit = row.Values.Keys.FirstOrDefault(k => IdentityDataExchangeHelpers.BlockedSensitiveColumnNames.Contains(k));
        if (sensitiveHit is not null)
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "SENSITIVE_COLUMN_FORBIDDEN", sensitiveHit, $"Forbidden sensitive column '{sensitiveHit}'.");

        var username = IdentityDataExchangeHelpers.GetValue(row.Values, "Username");
        if (!string.IsNullOrWhiteSpace(username) && username.Length > 100)
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "MAX_LENGTH_EXCEEDED", "Username", "Username exceeds maximum length of 100 characters.");

        var rawEmail = IdentityDataExchangeHelpers.GetValue(row.Values, "Email");
        if (!string.IsNullOrWhiteSpace(rawEmail) && !IdentityDataExchangeHelpers.IsValidEmail(rawEmail, 100))
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_EMAIL", "Email", $"Email '{rawEmail}' is invalid or exceeds 100 characters.");
        var email = IdentityDataExchangeHelpers.NormalizeEmail(rawEmail);

        var rawPhone = IdentityDataExchangeHelpers.GetValue(row.Values, "PhoneNumber");
        if (!IdentityDataExchangeHelpers.TryValidatePhoneNumber(rawPhone, 20, out var phoneErrCode, out var phoneErrMsg))
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, phoneErrCode, "PhoneNumber", phoneErrMsg);
        var phoneNumber = IdentityDataExchangeHelpers.NormalizePhone(rawPhone);

        User? existing = null;
        if (IdentityDataExchangeHelpers.TryResolveTargetId(row) is { } targetId && byId.TryGetValue(targetId, out var foundById))
            existing = foundById;
        else if (username is not null && byUsername.TryGetValue(username.ToLowerInvariant(), out var foundByUser))
            existing = foundByUser;
        else if (email is not null && byEmail.TryGetValue(email, out var foundByEmail))
            existing = foundByEmail;

        if (context.Mode == DataExchangeImportMode.Insert && existing is not null)
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "DUPLICATE_NATURAL_KEY", "Username", "A user with this username or email already exists.");
        if (context.Mode == DataExchangeImportMode.Update && existing is null)
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "RECORD_NOT_FOUND", "Username", "Matching tenant user was not found for Update mode.");

        DateTime? birthDate = null;
        if (IdentityDataExchangeHelpers.GetValue(row.Values, "BirthDate") is { } birthStr)
        {
            if (!IdentityDataExchangeHelpers.TryParseUtcDateTime(birthStr, context.TimeZoneId, out var parsedDob))
                return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_DATE", "BirthDate", $"'{birthStr}' is not a valid BirthDate.");

            birthDate = parsedDob;
        }

        var rawGender = IdentityDataExchangeHelpers.GetValue(row.Values, "Gender");
        if (!IdentityDataExchangeHelpers.TryParseGender(rawGender, out var parsedGender))
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_ENUM", "Gender", $"'{rawGender}' is not a valid Gender.");

        bool? parsedActive = null;
        if (IdentityDataExchangeHelpers.GetValue(row.Values, "IsActive") is { } activeStr)
        {
            if (!IdentityDataExchangeHelpers.TryParseBool(activeStr, out var aVal))
                return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_BOOLEAN", "IsActive", $"'{activeStr}' is not a valid boolean for IsActive.");

            parsedActive = aVal;
        }

        if (existing is null)
        {
            return await CreateUserFromRowAsync(
                row,
                context,
                username,
                email,
                phoneNumber,
                birthDate,
                parsedGender,
                parsedActive,
                collidingUsers,
                byUsername,
                byEmail,
                credentials,
                pendingInviteEmails
            );
        }

        return UpdateUserFromRow(existing, row, context, phoneNumber, birthDate, parsedGender, parsedActive);
    }

    private async Task<DataExchangeRowOutcome> CreateUserFromRowAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        string? username,
        string? email,
        string? phoneNumber,
        DateTime? birthDate,
        int? parsedGender,
        bool? parsedActive,
        ICollection<CollidingUserProjection> collidingUsers,
        IDictionary<string, User> byUsername,
        IDictionary<string, User> byEmail,
        ICollection<DataExchangeGeneratedCredential> credentials,
        ICollection<(Guid UserId, string Email, string Username, string RawToken)> pendingInviteEmails
    )
    {
        if (string.IsNullOrWhiteSpace(username))
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "REQUIRED_FIELD", "Username", "Username is required for user creation.");

        if (context.OnboardingMode == DataExchangeIdentityOnboardingMode.ThrottledActivationEmails
            && string.IsNullOrWhiteSpace(email))
        {
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "REQUIRED_FIELD", "Email", "Email is required when OnboardingMode is ThrottledActivationEmails.");
        }

        // Enforce global index uniqueness cleanly without leaking cross-tenant identity details
        if (collidingUsers.Any(c =>
            string.Equals(c.Username, username.ToLowerInvariant(), StringComparison.OrdinalIgnoreCase)
            || (email is not null && string.Equals(c.Email, email, StringComparison.OrdinalIgnoreCase))))
        {
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "UNIQUE_CONSTRAINT_UNAVAILABLE", "Username", "The requested username or email is unavailable.");
        }

        string passwordHash;
        bool isAccountActivated;
        bool mustChangePassword;
        string? setupTokenHash = null;
        DateTime? setupTokenExpiry = null;
        string? rawSetupToken = null;

        switch (context.OnboardingMode)
        {
            case DataExchangeIdentityOnboardingMode.OneTimeAutoPassword:
            {
                var tempPassword = IdentityDataExchangeHelpers.GenerateOneTimePassword();
                passwordHash = passwordHasher.Hash(tempPassword);
                isAccountActivated = true;
                mustChangePassword = true;
                credentials.Add(new DataExchangeGeneratedCredential(row.RowNumber, email ?? string.Empty, username, tempPassword));
                break;
            }
            case DataExchangeIdentityOnboardingMode.ThrottledActivationEmails:
            case DataExchangeIdentityOnboardingMode.StagedPendingInvite:
            default:
            {
                passwordHash = passwordHasher.Hash(IdentityDataExchangeHelpers.GenerateDummyUnusablePassword());
                isAccountActivated = false;
                mustChangePassword = false;
                rawSetupToken = IdentityDataExchangeHelpers.GenerateSecureToken();
                setupTokenHash = IdentityDataExchangeHelpers.HashToken(rawSetupToken);
                setupTokenExpiry = DateTime.UtcNow.AddHours(24);
                break;
            }
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            TenantId = context.TenantId,
            Username = username,
            Email = email,
            PasswordHash = passwordHash,
            FirstName = IdentityDataExchangeHelpers.GetValue(row.Values, "FirstName"),
            LastName = IdentityDataExchangeHelpers.GetValue(row.Values, "LastName"),
            MiddleName = IdentityDataExchangeHelpers.GetValue(row.Values, "MiddleName"),
            PhoneNumber = phoneNumber,
            NationalId = IdentityDataExchangeHelpers.GetValue(row.Values, "NationalId"),
            BirthDate = birthDate,
            Gender = parsedGender,
            Country = IdentityDataExchangeHelpers.GetValue(row.Values, "Country"),
            Government = IdentityDataExchangeHelpers.GetValue(row.Values, "Government"),
            City = IdentityDataExchangeHelpers.GetValue(row.Values, "City"),
            IsActive = parsedActive ?? true,
            IsAccountActivated = isAccountActivated,
            MustChangePassword = mustChangePassword,
            AccountSetupTokenHash = setupTokenHash,
            AccountSetupTokenExpiry = setupTokenExpiry,
            CreatedBy = context.ActorUserId,
        };

        await db.Users.AddAsync(user, context.CancellationToken);
        byUsername[username.ToLowerInvariant()] = user;
        if (email is not null)
            byEmail[email] = user;
        collidingUsers.Add(new CollidingUserProjection(user.Id, context.TenantId, false, username.ToLowerInvariant(), email));

        if (context.OnboardingMode == DataExchangeIdentityOnboardingMode.ThrottledActivationEmails
            && rawSetupToken is not null
            && !string.IsNullOrWhiteSpace(email))
        {
            pendingInviteEmails.Add((user.Id, email, username, rawSetupToken));
        }

        return new DataExchangeRowOutcome(row.RowNumber, true, user.Id, true, row.ExternalKey, null, null, null);
    }

    private static DataExchangeRowOutcome UpdateUserFromRow(
        User existing,
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        string? phoneNumber,
        DateTime? birthDate,
        int? parsedGender,
        bool? parsedActive
    )
    {
        if (IdentityDataExchangeHelpers.HasMappedField(context, "FirstName"))
            existing.FirstName = IdentityDataExchangeHelpers.GetValue(row.Values, "FirstName");
        if (IdentityDataExchangeHelpers.HasMappedField(context, "LastName"))
            existing.LastName = IdentityDataExchangeHelpers.GetValue(row.Values, "LastName");
        if (IdentityDataExchangeHelpers.HasMappedField(context, "MiddleName"))
            existing.MiddleName = IdentityDataExchangeHelpers.GetValue(row.Values, "MiddleName");
        if (IdentityDataExchangeHelpers.HasMappedField(context, "PhoneNumber"))
            existing.PhoneNumber = phoneNumber;
        if (IdentityDataExchangeHelpers.HasMappedField(context, "NationalId"))
            existing.NationalId = IdentityDataExchangeHelpers.GetValue(row.Values, "NationalId");
        if (IdentityDataExchangeHelpers.HasMappedField(context, "BirthDate") && birthDate.HasValue)
            existing.BirthDate = birthDate;
        if (IdentityDataExchangeHelpers.HasMappedField(context, "Gender") && parsedGender.HasValue)
            existing.Gender = parsedGender;
        if (IdentityDataExchangeHelpers.HasMappedField(context, "Country"))
            existing.Country = IdentityDataExchangeHelpers.GetValue(row.Values, "Country");
        if (IdentityDataExchangeHelpers.HasMappedField(context, "Government"))
            existing.Government = IdentityDataExchangeHelpers.GetValue(row.Values, "Government");
        if (IdentityDataExchangeHelpers.HasMappedField(context, "City"))
            existing.City = IdentityDataExchangeHelpers.GetValue(row.Values, "City");
        if (IdentityDataExchangeHelpers.HasMappedField(context, "IsActive") && parsedActive.HasValue)
            existing.IsActive = parsedActive.Value;

        existing.ModifiedAt = DateTime.UtcNow;
        existing.ModifiedBy = context.ActorUserId;
        return new DataExchangeRowOutcome(row.RowNumber, true, existing.Id, false, row.ExternalKey, null, null, null);
    }
}
