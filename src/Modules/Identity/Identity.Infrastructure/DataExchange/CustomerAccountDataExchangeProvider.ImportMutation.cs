using Core.Application.DataExchange;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// CustomerAccount creation and update mutation routines for <see cref="CustomerAccountDataExchangeProvider"/>.
/// </summary>
public sealed partial class CustomerAccountDataExchangeProvider
{
    private async Task<DataExchangeRowOutcome> CreateCustomerAccountFromRowAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        string? username,
        string? email,
        string? phoneNumber,
        DateTime? birthDate,
        int? parsedGender,
        bool? parsedActive,
        ICollection<CollidingCustomerAccountProjection> collidingCustomerAccounts,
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
        if (string.IsNullOrWhiteSpace(username))
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "REQUIRED_FIELD",
                "Username",
                "Username is required for customer account creation."
            );

        if (
            context.OnboardingMode == DataExchangeIdentityOnboardingMode.ThrottledActivationEmails
            && string.IsNullOrWhiteSpace(email)
        )
        {
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "REQUIRED_FIELD",
                "Email",
                "Email is required when OnboardingMode is ThrottledActivationEmails."
            );
        }

        // Enforce global index uniqueness cleanly without leaking cross-tenant identity details
        if (
            collidingCustomerAccounts.Any(c =>
                string.Equals(
                    c.Username,
                    username.ToLowerInvariant(),
                    StringComparison.OrdinalIgnoreCase
                )
                || (
                    email is not null
                    && string.Equals(c.Email, email, StringComparison.OrdinalIgnoreCase)
                )
            )
        )
        {
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "UNIQUE_CONSTRAINT_UNAVAILABLE",
                "Username",
                "The requested username or email is unavailable."
            );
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
                credentials.Add(
                    new DataExchangeGeneratedCredential(
                        row.RowNumber,
                        email ?? string.Empty,
                        username,
                        tempPassword
                    )
                );
                break;
            }
            case DataExchangeIdentityOnboardingMode.ThrottledActivationEmails:
            case DataExchangeIdentityOnboardingMode.StagedPendingInvite:
            default:
            {
                passwordHash = passwordHasher.Hash(
                    IdentityDataExchangeHelpers.GenerateDummyUnusablePassword()
                );
                isAccountActivated = false;
                mustChangePassword = false;
                rawSetupToken = IdentityDataExchangeHelpers.GenerateSecureToken();
                setupTokenHash = IdentityDataExchangeHelpers.HashToken(rawSetupToken);
                setupTokenExpiry = DateTime.UtcNow.AddHours(24);
                break;
            }
        }

        var customerAccount = new CustomerAccount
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

        await db.CustomerAccounts.AddAsync(customerAccount, context.CancellationToken);
        byUsername[username.ToLowerInvariant()] = customerAccount;
        if (email is not null)
            byEmail[email] = customerAccount;
        collidingCustomerAccounts.Add(
            new CollidingCustomerAccountProjection(
                customerAccount.Id,
                context.TenantId,
                false,
                username.ToLowerInvariant(),
                email
            )
        );

        if (
            context.OnboardingMode == DataExchangeIdentityOnboardingMode.ThrottledActivationEmails
            && rawSetupToken is not null
            && !string.IsNullOrWhiteSpace(email)
        )
        {
            pendingInviteEmails.Add((customerAccount.Id, email, username, rawSetupToken));
        }

        return new DataExchangeRowOutcome(
            row.RowNumber,
            true,
            customerAccount.Id,
            true,
            row.ExternalKey,
            null,
            null,
            null
        );
    }

    private static DataExchangeRowOutcome UpdateCustomerAccountFromRow(
        CustomerAccount existing,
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
        if (
            IdentityDataExchangeHelpers.HasMappedField(context, "IsActive") && parsedActive.HasValue
        )
            existing.IsActive = parsedActive.Value;

        existing.ModifiedAt = DateTime.UtcNow;
        existing.ModifiedBy = context.ActorUserId;
        return new DataExchangeRowOutcome(
            row.RowNumber,
            true,
            existing.Id,
            false,
            row.ExternalKey,
            null,
            null,
            null
        );
    }
}
