using Core.Application.DataExchange;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Row validation, preloaded role/group resolution, and per-row import processing for <see cref="AdminDataExchangeProvider"/>.
/// </summary>
public sealed partial class AdminDataExchangeProvider
{
    private async Task<DataExchangeRowOutcome> ProcessImportRowAsync(
        DataExchangeRowPayload row,
        string tenantCode,
        DataExchangeExecutionContext context,
        PreloadedChunkAssignability assignability,
        ICollection<CollidingAdminProjection> collidingAdmins,
        IReadOnlyDictionary<Guid, Admin> byId,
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
        if (!string.IsNullOrWhiteSpace(rawUsername) && rawUsername.Length > 100)
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "MAX_LENGTH_EXCEEDED", "Username", "Username exceeds maximum length of 100 characters.");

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
        if (fullUsername is not null && fullUsername.Length > 100)
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "MAX_LENGTH_EXCEEDED", "Username", "Prefixed administrator username exceeds maximum length of 100 characters.");

        Admin? existing = null;
        if (IdentityDataExchangeHelpers.TryResolveTargetId(row) is { } targetId && byId.TryGetValue(targetId, out var foundById))
            existing = foundById;
        else if (email is not null && byEmail.TryGetValue(email, out var foundByEmail))
            existing = foundByEmail;
        else if (fullUsername is not null && byUsername.TryGetValue(fullUsername.ToLowerInvariant(), out var foundByUsername))
            existing = foundByUsername;

        if (context.Mode == DataExchangeImportMode.Insert && existing is not null)
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "DUPLICATE_NATURAL_KEY", "Email", "An administrator with this email or username already exists.");
        if (context.Mode == DataExchangeImportMode.Update && existing is null)
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "RECORD_NOT_FOUND", "Email", "Matching tenant administrator was not found for Update mode.");
        if (existing is not null && (existing.IsProtected || existing.IsSuperAdmin || existing.TenantId != context.TenantId))
            return new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "PROTECTED_ADMIN_IMMUTABLE", "Username", "Protected or cross-tenant administrator accounts cannot be modified via Data Exchange.");

        var (roleError, resolvedRoleIds) = ResolveValidatedRoleIds(row, rolesByCode, assignability);
        if (roleError is not null)
            return roleError;

        var (groupError, resolvedGroupIds) = ResolveValidatedGroupIds(row, groupsByCode, assignability);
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
                collidingAdmins,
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

    private static (DataExchangeRowOutcome? Error, List<Guid> RoleIds) ResolveValidatedRoleIds(
        DataExchangeRowPayload row,
        IReadOnlyDictionary<string, Role> rolesByCode,
        PreloadedChunkAssignability assignability
    )
    {
        var rowRoleCodes = IdentityDataExchangeHelpers.ParseRoleCodes(IdentityDataExchangeHelpers.GetValue(row.Values, "RoleCodes"));
        var resolvedRoleIds = new List<Guid>(rowRoleCodes.Count);
        foreach (var code in rowRoleCodes)
        {
            if (!rolesByCode.TryGetValue(code.ToLowerInvariant(), out var roleEntity))
                return (new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_ROLE_CODE", "RoleCodes", $"Role code '{code}' does not exist in tenant scope."), resolvedRoleIds);

            if (assignability.RoleErrorsById.TryGetValue(roleEntity.Id, out var forbiddenMsg))
                return (new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "ROLE_FORBIDDEN", "RoleCodes", forbiddenMsg), resolvedRoleIds);

            resolvedRoleIds.Add(roleEntity.Id);
        }

        return (null, resolvedRoleIds);
    }

    private static (DataExchangeRowOutcome? Error, List<Guid> GroupIds) ResolveValidatedGroupIds(
        DataExchangeRowPayload row,
        IReadOnlyDictionary<string, UserGroup> groupsByCode,
        PreloadedChunkAssignability assignability
    )
    {
        var rowGroupCodes = IdentityDataExchangeHelpers.ParseDelimitedCodes(IdentityDataExchangeHelpers.GetValue(row.Values, "UserGroupCodes"));
        var resolvedGroupIds = new List<Guid>(rowGroupCodes.Count);
        foreach (var code in rowGroupCodes)
        {
            if (!groupsByCode.TryGetValue(code.ToLowerInvariant(), out var groupEntity))
                return (new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "INVALID_USER_GROUP_CODE", "UserGroupCodes", $"User group code '{code}' does not exist or is inactive in tenant scope."), []);

            if (assignability.GroupErrorsById.TryGetValue(groupEntity.Id, out var forbiddenMsg))
                return (new DataExchangeRowOutcome(row.RowNumber, false, null, false, row.ExternalKey, "USER_GROUP_FORBIDDEN", "UserGroupCodes", forbiddenMsg), resolvedGroupIds);

            resolvedGroupIds.Add(groupEntity.Id);
        }

        return (null, resolvedGroupIds.Distinct().ToList());
    }
}
