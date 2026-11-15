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
        IDictionary<string, Admin> byEmail,
        IDictionary<string, Admin> byUsername,
        ICollection<DataExchangeGeneratedCredential> credentials,
        ICollection<(Guid AdminId, string Email, string Username, string RawToken)> pendingInviteEmails
    )
    {
        if (string.IsNullOrWhiteSpace(fullUsername) || string.IsNullOrWhiteSpace(email))
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "REQUIRED_FIELD", "Username", "Username and Email are required for admin creation.");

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

        if (IdentityDataExchangeHelpers.HasMappedField(context, "RoleCodes") && resolvedRoleIds.Count > 0)
        {
            var existingRoleIds = existing.AdminRoles.Where(ar => !ar.IsDeleted).Select(ar => ar.RoleId).ToHashSet();
            foreach (var roleId in resolvedRoleIds.Where(rid => !existingRoleIds.Contains(rid)))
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

        if (IdentityDataExchangeHelpers.HasMappedField(context, "UserGroupCodes") && resolvedGroupIds.Count > 0)
        {
            var existingGroupIds = existing.AdminUserGroups.Where(aug => !aug.IsDeleted).Select(aug => aug.UserGroupId).ToHashSet();
            foreach (var groupId in resolvedGroupIds.Where(gid => !existingGroupIds.Contains(gid)))
            {
                existing.AdminUserGroups.Add(new AdminUserGroup
                {
                    Id = Guid.NewGuid(),
                    AdminId = existing.Id,
                    UserGroupId = groupId,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = context.ActorUserId,
                });
            }
        }

        existing.ModifiedAt = DateTime.UtcNow;
        existing.ModifiedBy = context.ActorUserId;
        return new DataExchangeRowOutcome(row.RowNumber, true, existing.Id, false, row.ExternalKey, null, null, null);
    }
}
