using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Identity.Application.Commands;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Row validation, role/group resolution, and per-row import processing for <see cref="AdminDataExchangeProvider"/>.
/// </summary>
public sealed partial class AdminDataExchangeProvider
{
    private async Task<DataExchangeRowOutcome> ProcessImportRowAsync(
        DataExchangeRowPayload row,
        string tenantCode,
        DataExchangeExecutionContext context,
        ICurrentUser actorProxy,
        Dictionary<string, Admin> byEmail,
        Dictionary<string, Admin> byUsername,
        IReadOnlyDictionary<string, Role> rolesByCode,
        IReadOnlyDictionary<string, UserGroup> groupsByCode,
        ICollection<DataExchangeGeneratedCredential> credentials,
        ICollection<(Guid AdminId, string Email, string Username, string RawToken)> pendingInviteEmails
    )
    {
        var sensitiveHit = row.Values.Keys.FirstOrDefault(k => IdentityDataExchangeHelpers.BlockedSensitiveColumnNames.Contains(k));
        if (sensitiveHit is not null)
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "SENSITIVE_COLUMN_FORBIDDEN", sensitiveHit, $"Forbidden sensitive column '{sensitiveHit}'.");

        var rawUsername = IdentityDataExchangeHelpers.GetValue(row.Values, "Username");
        var rawEmail = IdentityDataExchangeHelpers.GetValue(row.Values, "Email");
        if (!string.IsNullOrWhiteSpace(rawEmail) && !IdentityDataExchangeHelpers.IsValidEmail(rawEmail, 200))
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_EMAIL", "Email", $"Email '{rawEmail}' is invalid.");
        var email = IdentityDataExchangeHelpers.NormalizeEmail(rawEmail);

        var rawPhone = IdentityDataExchangeHelpers.GetValue(row.Values, "PhoneNumber");
        if (!IdentityDataExchangeHelpers.TryValidatePhoneNumber(rawPhone, 20, out var phoneErrCode, out var phoneErrMsg))
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, phoneErrCode, "PhoneNumber", phoneErrMsg);
        var phoneNumber = IdentityDataExchangeHelpers.NormalizePhone(rawPhone);

        var fullUsername = rawUsername is not null
            ? IdentityDataExchangeHelpers.BuildPrefixedAdminUsername(tenantCode, rawUsername)
            : null;

        Admin? existing = null;
        if (email is not null && byEmail.TryGetValue(email, out var foundByEmail))
            existing = foundByEmail;
        else if (fullUsername is not null && byUsername.TryGetValue(fullUsername.ToLowerInvariant(), out var foundByUsername))
            existing = foundByUsername;

        if (context.Mode == DataExchangeImportMode.Insert && existing is not null)
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "DUPLICATE_NATURAL_KEY", "Email", "An administrator with this email or username already exists.");
        if (context.Mode == DataExchangeImportMode.Update && existing is null)
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "RECORD_NOT_FOUND", "Email", "Matching tenant administrator was not found for Update mode.");
        if (existing is not null && (existing.IsProtected || existing.IsSuperAdmin || existing.TenantId != context.TenantId))
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "PROTECTED_ADMIN_IMMUTABLE", "Username", "Protected or cross-tenant administrator accounts cannot be modified via Data Exchange.");

        var (roleError, resolvedRoleIds) = await ResolveValidatedRoleIdsAsync(row, context, actorProxy, rolesByCode);
        if (roleError is not null)
            return roleError;

        var (groupError, resolvedGroupIds) = await ResolveValidatedGroupIdsAsync(row, context, actorProxy, groupsByCode);
        if (groupError is not null)
            return groupError;

        if (!TryParseBoolField(row, "IsActive", out var parsedActive, out var activeErr))
            return activeErr!;
        if (!TryParseBoolField(row, "IsAvailableForOperations", out var parsedAvailable, out var availableErr))
            return availableErr!;

        if (existing is null)
        {
            return await CreateAdminFromRowAsync(
                row,
                context,
                fullUsername,
                email,
                phoneNumber,
                parsedActive,
                parsedAvailable,
                resolvedRoleIds,
                resolvedGroupIds,
                byEmail,
                byUsername,
                credentials,
                pendingInviteEmails
            );
        }

        return UpdateAdminFromRow(
            existing,
            row,
            context,
            phoneNumber,
            parsedActive,
            parsedAvailable,
            resolvedRoleIds,
            resolvedGroupIds
        );
    }

    private static bool TryParseBoolField(
        DataExchangeRowPayload row,
        string key,
        out bool? parsedValue,
        out DataExchangeRowOutcome? errorOutcome
    )
    {
        parsedValue = null;
        errorOutcome = null;
        if (IdentityDataExchangeHelpers.GetValue(row.Values, key) is not { } rawStr)
            return true;

        if (!IdentityDataExchangeHelpers.TryParseBool(rawStr, out var val))
        {
            errorOutcome = new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_BOOLEAN", key, $"'{rawStr}' is not a valid boolean for {key}.");
            return false;
        }

        parsedValue = val;
        return true;
    }

    private async Task<(DataExchangeRowOutcome? Error, List<Guid> RoleIds)> ResolveValidatedRoleIdsAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        ICurrentUser actorProxy,
        IReadOnlyDictionary<string, Role> rolesByCode
    )
    {
        var rowRoleCodes = IdentityDataExchangeHelpers.ParseRoleCodes(IdentityDataExchangeHelpers.GetValue(row.Values, "RoleCodes"));
        var resolvedRoleIds = new List<Guid>(rowRoleCodes.Count);
        foreach (var code in rowRoleCodes)
        {
            if (rolesByCode.TryGetValue(code.ToLowerInvariant(), out var roleEntity))
                resolvedRoleIds.Add(roleEntity.Id);
            else
                return (new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_ROLE_CODE", "RoleCodes", $"Role code '{code}' does not exist in tenant scope."), resolvedRoleIds);
        }

        if (resolvedRoleIds.Count > 0)
        {
            var roleCheck = await RoleAssignabilityGuard.ValidateRoleIdsAsync(
                roleRepository,
                adminRepository,
                actorProxy,
                resolvedRoleIds,
                context.TenantId,
                localizer,
                context.CancellationToken
            );
            if (roleCheck.IsFailure)
                return (new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "ROLE_FORBIDDEN", "RoleCodes", roleCheck.Error.Message), resolvedRoleIds);
        }

        return (null, resolvedRoleIds);
    }

    private async Task<(DataExchangeRowOutcome? Error, List<Guid> GroupIds)> ResolveValidatedGroupIdsAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        ICurrentUser actorProxy,
        IReadOnlyDictionary<string, UserGroup> groupsByCode
    )
    {
        var rowGroupCodes = IdentityDataExchangeHelpers.ParseDelimitedCodes(IdentityDataExchangeHelpers.GetValue(row.Values, "UserGroupCodes"));
        var resolvedGroups = new List<UserGroup>(rowGroupCodes.Count);
        foreach (var code in rowGroupCodes)
        {
            if (groupsByCode.TryGetValue(code.ToLowerInvariant(), out var groupEntity))
                resolvedGroups.Add(groupEntity);
            else
                return (new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_USER_GROUP_CODE", "UserGroupCodes", $"User group code '{code}' does not exist or is inactive in tenant scope."), []);
        }

        var resolvedGroupIds = resolvedGroups.Select(g => g.Id).Distinct().ToList();
        if (resolvedGroups.Count == 0)
            return (null, resolvedGroupIds);

        var groupRoles = resolvedGroups
            .SelectMany(g => g.UserGroupRoles)
            .Where(ugr => !ugr.IsDeleted && ugr.IsActive && ugr.Role is not null && !ugr.Role.IsDeleted)
            .Select(ugr => ugr.Role)
            .DistinctBy(r => r.Id)
            .ToList();

        if (groupRoles.Any(r => string.Equals(r.Code, "SYSTEM_SUPER_ADMIN", StringComparison.OrdinalIgnoreCase)))
            return (new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "USER_GROUP_FORBIDDEN", "UserGroupCodes", "User groups linked to SYSTEM_SUPER_ADMIN cannot be assigned via Data Exchange."), resolvedGroupIds);

        if (groupRoles.Count > 0)
        {
            var groupCheck = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
                roleRepository,
                adminRepository,
                actorProxy,
                groupRoles,
                localizer,
                context.CancellationToken
            );
            if (groupCheck.IsFailure)
                return (new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "USER_GROUP_FORBIDDEN", "UserGroupCodes", groupCheck.Error.Message), resolvedGroupIds);
        }

        return (null, resolvedGroupIds);
    }
}
