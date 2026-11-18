using Core.Application.DataExchange;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Administrator creation and update mutation routines for <see cref="AdminDataExchangeProvider"/>.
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
        IDictionary<string, Admin> byEmail,
        IDictionary<string, Admin> byUsername,
        ICollection<DataExchangeGeneratedCredential> credentials,
        ICollection<(Guid AdminId, string Email, string Username, string RawToken)> pendingInviteEmails
    )
    {
        if (string.IsNullOrWhiteSpace(fullUsername) || string.IsNullOrWhiteSpace(email))
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "REQUIRED_FIELD", "Username", "Username and Email are required for admin creation.");

        // Guard against soft-deleted or cross-tenant unique index collisions before SaveChangesAsync
        if (collidingAdmins.Any(c =>
            string.Equals(c.Username, fullUsername, StringComparison.OrdinalIgnoreCase)
            || (c.TenantId == context.TenantId && string.Equals(c.Email, email, StringComparison.OrdinalIgnoreCase))))
        {
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "UNIQUE_CONSTRAINT_UNAVAILABLE", "Username", "An administrator with this username or email already exists (including archived records).");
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
                credentials.Add(new DataExchangeGeneratedCredential(row.RowNumber, email, fullUsername, tempPassword));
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

        var admin = new Admin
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
            admin.AdminRoles.Add(new AdminRole
            {
                Id = Guid.NewGuid(),
                AdminId = admin.Id,
                RoleId = roleId,
                TenantId = context.TenantId,
                InheritToChildren = true,
                IsActive = true,
                CreatedBy = context.ActorUserId,
            });
        }

        foreach (var groupId in resolvedGroupIds)
        {
            admin.AdminUserGroups.Add(new AdminUserGroup
            {
                Id = Guid.NewGuid(),
                AdminId = admin.Id,
                UserGroupId = groupId,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = context.ActorUserId,
            });
        }

        await db.Admins.AddAsync(admin, context.CancellationToken);
        byEmail[email] = admin;
        byUsername[fullUsername.ToLowerInvariant()] = admin;
        collidingAdmins.Add(new CollidingAdminProjection(admin.Id, context.TenantId, false, fullUsername.ToLowerInvariant(), email));

        if (context.OnboardingMode == DataExchangeIdentityOnboardingMode.ThrottledActivationEmails
            && rawSetupToken is not null)
        {
            pendingInviteEmails.Add((admin.Id, email, fullUsername, rawSetupToken));
        }

        return new DataExchangeRowOutcome(row.RowNumber, true, admin.Id, true, row.ExternalKey, null, null, null);
    }

    private static DataExchangeRowOutcome UpdateAdminFromRow(
        Admin existing,
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        string? phoneNumber,
        bool? parsedActive,
        bool? parsedAvailable,
        IReadOnlyCollection<Guid> resolvedRoleIds,
        IReadOnlyCollection<Guid> resolvedGroupIds
    )
    {
        var now = DateTime.UtcNow;

        if (IdentityDataExchangeHelpers.HasMappedField(context, "FirstName"))
            existing.FirstName = IdentityDataExchangeHelpers.GetValue(row.Values, "FirstName");
        if (IdentityDataExchangeHelpers.HasMappedField(context, "LastName"))
            existing.LastName = IdentityDataExchangeHelpers.GetValue(row.Values, "LastName");
        if (IdentityDataExchangeHelpers.HasMappedField(context, "PhoneNumber"))
            existing.PhoneNumber = phoneNumber;
        if (IdentityDataExchangeHelpers.HasMappedField(context, "StaffCode"))
            existing.StaffCode = IdentityDataExchangeHelpers.GetValue(row.Values, "StaffCode");
        if (IdentityDataExchangeHelpers.HasMappedField(context, "Bio"))
            existing.Bio = IdentityDataExchangeHelpers.GetValue(row.Values, "Bio");
        if (IdentityDataExchangeHelpers.HasMappedField(context, "ClubAffiliation"))
            existing.ClubAffiliation = IdentityDataExchangeHelpers.GetValue(row.Values, "ClubAffiliation");
        if (IdentityDataExchangeHelpers.HasMappedField(context, "ActiveBranchName"))
            existing.ActiveBranchName = IdentityDataExchangeHelpers.GetValue(row.Values, "ActiveBranchName");
        if (IdentityDataExchangeHelpers.HasMappedField(context, "IsAvailableForOperations") && parsedAvailable.HasValue)
            existing.IsAvailableForOperations = parsedAvailable.Value;
        if (IdentityDataExchangeHelpers.HasMappedField(context, "Notes"))
            existing.Notes = IdentityDataExchangeHelpers.GetValue(row.Values, "Notes");
        if (IdentityDataExchangeHelpers.HasMappedField(context, "IsActive") && parsedActive.HasValue)
            existing.IsActive = parsedActive.Value;

        if (IdentityDataExchangeHelpers.HasMappedField(context, "RoleCodes"))
        {
            var desiredRoleIds = resolvedRoleIds.ToHashSet();
            var seenRoleIds = new HashSet<Guid>();

            foreach (var ar in existing.AdminRoles.Where(ar => ar.TenantId == context.TenantId))
            {
                seenRoleIds.Add(ar.RoleId);
                if (desiredRoleIds.Contains(ar.RoleId))
                {
                    ar.IsDeleted = false;
                    ar.DeletedAt = null;
                    ar.DeletedBy = null;
                    ar.IsActive = true;
                    ar.ModifiedAt = now;
                    ar.ModifiedBy = context.ActorUserId;
                }
                else if (!ar.IsDeleted || ar.IsActive)
                {
                    ar.IsActive = false;
                    ar.IsDeleted = true;
                    ar.DeletedAt = now;
                    ar.DeletedBy = context.ActorUserId;
                    ar.ModifiedAt = now;
                    ar.ModifiedBy = context.ActorUserId;
                }
            }

            foreach (var roleId in desiredRoleIds.Where(rid => !seenRoleIds.Contains(rid)))
            {
                existing.AdminRoles.Add(new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = existing.Id,
                    RoleId = roleId,
                    TenantId = context.TenantId,
                    InheritToChildren = true,
                    IsActive = true,
                    CreatedBy = context.ActorUserId,
                });
            }
        }

        if (IdentityDataExchangeHelpers.HasMappedField(context, "UserGroupCodes"))
        {
            var desiredGroupIds = resolvedGroupIds.ToHashSet();
            var seenGroupIds = new HashSet<Guid>();

            foreach (var aug in existing.AdminUserGroups)
            {
                seenGroupIds.Add(aug.UserGroupId);
                if (desiredGroupIds.Contains(aug.UserGroupId))
                {
                    aug.IsDeleted = false;
                    aug.DeletedAt = null;
                    aug.DeletedBy = null;
                    aug.IsActive = true;
                    aug.ModifiedAt = now;
                    aug.ModifiedBy = context.ActorUserId;
                }
                else if (!aug.IsDeleted || aug.IsActive)
                {
                    aug.IsActive = false;
                    aug.IsDeleted = true;
                    aug.DeletedAt = now;
                    aug.DeletedBy = context.ActorUserId;
                    aug.ModifiedAt = now;
                    aug.ModifiedBy = context.ActorUserId;
                }
            }

            foreach (var groupId in desiredGroupIds.Where(gid => !seenGroupIds.Contains(gid)))
            {
                existing.AdminUserGroups.Add(new AdminUserGroup
                {
                    Id = Guid.NewGuid(),
                    AdminId = existing.Id,
                    UserGroupId = groupId,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = context.ActorUserId,
                });
            }
        }

        existing.ModifiedAt = now;
        existing.ModifiedBy = context.ActorUserId;
        return new DataExchangeRowOutcome(row.RowNumber, true, existing.Id, false, row.ExternalKey, null, null, null);
    }
}
