using Core.Application.DataExchange;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Existing administrator field, role, and user-group update mutation routine for <see cref="AdminDataExchangeProvider"/>.
/// </summary>
public sealed partial class AdminDataExchangeProvider
{
    private DataExchangeRowOutcome UpdateAdminFromRow(
        global::Identity.Domain.Entities.User existing,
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
            existing.ClubAffiliation = IdentityDataExchangeHelpers.GetValue(
                row.Values,
                "ClubAffiliation"
            );
        if (IdentityDataExchangeHelpers.HasMappedField(context, "ActiveBranchName"))
            existing.ActiveBranchName = IdentityDataExchangeHelpers.GetValue(
                row.Values,
                "ActiveBranchName"
            );
        if (
            IdentityDataExchangeHelpers.HasMappedField(context, "IsAvailableForOperations")
            && parsedAvailable.HasValue
        )
            existing.IsAvailableForOperations = parsedAvailable.Value;
        if (IdentityDataExchangeHelpers.HasMappedField(context, "Notes"))
            existing.Notes = IdentityDataExchangeHelpers.GetValue(row.Values, "Notes");
        if (
            IdentityDataExchangeHelpers.HasMappedField(context, "IsActive") && parsedActive.HasValue
        )
            existing.IsActive = parsedActive.Value;

        if (IdentityDataExchangeHelpers.HasMappedField(context, "RoleCodes"))
        {
            var desiredRoleIds = resolvedRoleIds.ToHashSet();
            var seenRoleIds = new HashSet<Guid>();

            foreach (var ar in existing.UserRoles.Where(ar => ar.TenantId == context.TenantId))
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
                db.UserRoles.Add(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        UserId = existing.Id,
                        RoleId = roleId,
                        TenantId = context.TenantId,
                        InheritToChildren = true,
                        IsActive = true,
                        CreatedBy = context.ActorUserId,
                    }
                );
            }
        }

        if (IdentityDataExchangeHelpers.HasMappedField(context, "UserGroupCodes"))
        {
            var desiredGroupIds = resolvedGroupIds.ToHashSet();
            var seenGroupIds = new HashSet<Guid>();

            foreach (var aug in existing.UserGroupMemberships)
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
                db.UserGroupMemberships.Add(
                    new UserGroupMembership
                    {
                        Id = Guid.NewGuid(),
                        UserId = existing.Id,
                        UserGroupId = groupId,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedBy = context.ActorUserId,
                    }
                );
            }
        }

        existing.ModifiedAt = now;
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
