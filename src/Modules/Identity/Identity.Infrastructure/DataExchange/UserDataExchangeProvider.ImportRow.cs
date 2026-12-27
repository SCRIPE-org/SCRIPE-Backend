using Core.Application.DataExchange;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Per-row import validation, matching, and dispatch orchestration for <see cref="UserDataExchangeProvider"/>.
/// </summary>
public sealed partial class UserDataExchangeProvider
{
    private async Task<DataExchangeRowOutcome> ProcessImportRowAsync(
        DataExchangeRowPayload row,
        string tenantCode,
        DataExchangeExecutionContext context,
        PreloadedChunkAssignability assignability,
        ICollection<CollidingUserProjection> collidingUsers,
        IReadOnlyDictionary<Guid, global::Identity.Domain.Entities.User> byId,
        Dictionary<string, global::Identity.Domain.Entities.User> byEmail,
        Dictionary<string, global::Identity.Domain.Entities.User> byUsername,
        IReadOnlyDictionary<string, Role> rolesByCode,
        IReadOnlyDictionary<string, UserGroup> groupsByCode,
        ICollection<DataExchangeGeneratedCredential> credentials,
        ICollection<(
            Guid UserId,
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

        var rawUsername = IdentityDataExchangeHelpers.GetValue(row.Values, "Username");
        if (!string.IsNullOrWhiteSpace(rawUsername) && rawUsername.Length > 100)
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
            && !IdentityDataExchangeHelpers.IsValidEmail(rawEmail, 200)
        )
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "INVALID_EMAIL",
                "Email",
                $"Email '{rawEmail}' is invalid."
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

        var fullUsername = rawUsername is not null
            ? IdentityDataExchangeHelpers.BuildPrefixedOperationalUsername(tenantCode, rawUsername)
            : null;
        if (fullUsername is not null && fullUsername.Length > 100)
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "MAX_LENGTH_EXCEEDED",
                "Username",
                "Prefixed operator username exceeds maximum length of 100 characters."
            );

        global::Identity.Domain.Entities.User? existing = null;
        if (
            IdentityDataExchangeHelpers.TryResolveTargetId(row) is { } targetId
            && byId.TryGetValue(targetId, out var foundById)
        )
            existing = foundById;
        else if (email is not null && byEmail.TryGetValue(email, out var foundByEmail))
            existing = foundByEmail;
        else if (
            fullUsername is not null
            && byUsername.TryGetValue(fullUsername.ToLowerInvariant(), out var foundByUsername)
        )
            existing = foundByUsername;

        if (context.Mode == DataExchangeImportMode.Insert && existing is not null)
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "DUPLICATE_NATURAL_KEY",
                "Email",
                "An operator with this email or username already exists."
            );
        if (context.Mode == DataExchangeImportMode.Update && existing is null)
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "RECORD_NOT_FOUND",
                "Email",
                "Matching tenant operator was not found for Update mode."
            );
        if (
            existing is not null
            && (
                existing.IsProtected
                || existing.IsSuperUser
                || existing.TenantId != context.TenantId
            )
        )
            return new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "PROTECTED_USER_IMMUTABLE",
                "Username",
                "Protected or cross-tenant operator accounts cannot be modified via Data Exchange."
            );

        var (roleError, resolvedRoleIds) = ResolveValidatedRoleIds(row, rolesByCode, assignability);
        if (roleError is not null)
            return roleError;

        var (groupError, resolvedGroupIds) = ResolveValidatedGroupIds(
            row,
            groupsByCode,
            assignability
        );
        if (groupError is not null)
            return groupError;

        if (!TryParseBoolField(row, "IsActive", out var parsedActive, out var activeErr))
            return activeErr!;
        if (
            !TryParseBoolField(
                row,
                "IsAvailableForOperations",
                out var parsedAvailable,
                out var availableErr
            )
        )
            return availableErr!;

        if (existing is null)
        {
            return await CreateUserFromRowAsync(
                row,
                context,
                fullUsername,
                email,
                phoneNumber,
                parsedActive,
                parsedAvailable,
                resolvedRoleIds,
                resolvedGroupIds,
                collidingUsers,
                byEmail,
                byUsername,
                credentials,
                pendingInviteEmails
            );
        }

        return UpdateUserFromRow(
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
}
