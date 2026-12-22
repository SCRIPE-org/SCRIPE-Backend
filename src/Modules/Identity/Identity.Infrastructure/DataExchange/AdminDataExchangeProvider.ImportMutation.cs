using Core.Application.DataExchange;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Administrator creation mutation routine for <see cref="AdminDataExchangeProvider"/>.
/// </summary>
public sealed partial class AdminDataExchangeProvider
{
    private async Task<DataExchangeRowOutcome> CreateAdminFromRowAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        string? fullUsername,
        string? email,
        string? phoneNumber,
        bool? parsedActive,
        bool? parsedAvailable,
        IReadOnlyCollection<Guid> resolvedRoleIds,
        IReadOnlyCollection<Guid> resolvedGroupIds,
        ICollection<CollidingAdminProjection> collidingAdmins,
        IDictionary<string, global::Identity.Domain.Entities.User> byEmail,
        IDictionary<string, global::Identity.Domain.Entities.User> byUsername,
        ICollection<DataExchangeGeneratedCredential> credentials,
        ICollection<(
            Guid AdminId,
            string Email,
            string Username,
            string RawToken
        )> pendingInviteEmails
    )
    {
        if (string.IsNullOrWhiteSpace(fullUsername) || string.IsNullOrWhiteSpace(email))
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "REQUIRED_FIELD",
                "Username",
                "Username and Email are required for admin creation."
            );

        // Guard against soft-deleted or cross-tenant unique index collisions before SaveChangesAsync
        if (
            collidingAdmins.Any(c =>
                string.Equals(c.Username, fullUsername, StringComparison.OrdinalIgnoreCase)
                || (
                    c.TenantId == context.TenantId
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
                "An administrator with this username or email already exists (including archived records)."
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
                        email,
                        fullUsername,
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

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = context.TenantId,
            Username = fullUsername,
            Email = email,
            PasswordHash = passwordHash,
            FirstName = IdentityDataExchangeHelpers.GetValue(row.Values, "FirstName"),
            LastName = IdentityDataExchangeHelpers.GetValue(row.Values, "LastName"),
            PhoneNumber = phoneNumber,
            StaffCode = IdentityDataExchangeHelpers.GetValue(row.Values, "StaffCode"),
            Bio = IdentityDataExchangeHelpers.GetValue(row.Values, "Bio"),
            ClubAffiliation = IdentityDataExchangeHelpers.GetValue(row.Values, "ClubAffiliation"),
            ActiveBranchName = IdentityDataExchangeHelpers.GetValue(row.Values, "ActiveBranchName"),
            IsAvailableForOperations = parsedAvailable ?? true,
            Notes = IdentityDataExchangeHelpers.GetValue(row.Values, "Notes"),
            IsActive = parsedActive ?? true,
            IsSuperAdmin = false,
            IsProtected = false,
            IsAccountActivated = isAccountActivated,
            MustChangePassword = mustChangePassword,
            AccountSetupTokenHash = setupTokenHash,
            AccountSetupTokenExpiry = setupTokenExpiry,
            PasswordLastChanged = isAccountActivated ? DateTime.UtcNow : null,
            CreatedBy = context.ActorUserId,
        };

        foreach (var roleId in resolvedRoleIds.Distinct())
        {
            admin.UserRoles.Add(
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    UserId = admin.Id,
                    RoleId = roleId,
                    TenantId = context.TenantId,
                    InheritToChildren = true,
                    IsActive = true,
                    CreatedBy = context.ActorUserId,
                }
            );
        }

        foreach (var groupId in resolvedGroupIds)
        {
            admin.UserGroupMemberships.Add(
                new UserGroupMembership
                {
                    Id = Guid.NewGuid(),
                    UserId = admin.Id,
                    UserGroupId = groupId,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = context.ActorUserId,
                }
            );
        }

        await db.Users.AddAsync(admin, context.CancellationToken);
        byEmail[email] = admin;
        byUsername[fullUsername.ToLowerInvariant()] = admin;
        collidingAdmins.Add(
            new CollidingAdminProjection(
                admin.Id,
                context.TenantId,
                false,
                fullUsername.ToLowerInvariant(),
                email
            )
        );

        if (
            context.OnboardingMode == DataExchangeIdentityOnboardingMode.ThrottledActivationEmails
            && rawSetupToken is not null
        )
        {
            pendingInviteEmails.Add((admin.Id, email, fullUsername, rawSetupToken));
        }

        return new DataExchangeRowOutcome(
            row.RowNumber,
            true,
            admin.Id,
            true,
            row.ExternalKey,
            null,
            null,
            null
        );
    }
}
