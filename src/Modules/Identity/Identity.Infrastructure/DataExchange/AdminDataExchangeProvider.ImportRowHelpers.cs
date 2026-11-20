using Core.Application.DataExchange;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Boolean field parsing and preloaded role/group resolution helpers for <see cref="AdminDataExchangeProvider"/>.
/// </summary>
public sealed partial class AdminDataExchangeProvider
{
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
            errorOutcome = new DataExchangeRowOutcome(
                row.RowNumber,
                false,
                null,
                false,
                row.ExternalKey,
                "INVALID_BOOLEAN",
                key,
                $"'{rawStr}' is not a valid boolean for {key}."
            );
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
        var rowRoleCodes = IdentityDataExchangeHelpers.ParseRoleCodes(
            IdentityDataExchangeHelpers.GetValue(row.Values, "RoleCodes")
        );
        var resolvedRoleIds = new List<Guid>(rowRoleCodes.Count);
        foreach (var code in rowRoleCodes)
        {
            if (!rolesByCode.TryGetValue(code.ToLowerInvariant(), out var roleEntity))
                return (
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "INVALID_ROLE_CODE",
                        "RoleCodes",
                        $"Role code '{code}' does not exist in tenant scope."
                    ),
                    resolvedRoleIds
                );

            if (assignability.RoleErrorsById.TryGetValue(roleEntity.Id, out var forbiddenMsg))
                return (
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "ROLE_FORBIDDEN",
                        "RoleCodes",
                        forbiddenMsg
                    ),
                    resolvedRoleIds
                );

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
        var rowGroupCodes = IdentityDataExchangeHelpers.ParseDelimitedCodes(
            IdentityDataExchangeHelpers.GetValue(row.Values, "UserGroupCodes")
        );
        var resolvedGroupIds = new List<Guid>(rowGroupCodes.Count);
        foreach (var code in rowGroupCodes)
        {
            if (!groupsByCode.TryGetValue(code.ToLowerInvariant(), out var groupEntity))
                return (
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "INVALID_USER_GROUP_CODE",
                        "UserGroupCodes",
                        $"User group code '{code}' does not exist or is inactive in tenant scope."
                    ),
                    []
                );

            if (assignability.GroupErrorsById.TryGetValue(groupEntity.Id, out var forbiddenMsg))
                return (
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        false,
                        null,
                        false,
                        row.ExternalKey,
                        "USER_GROUP_FORBIDDEN",
                        "UserGroupCodes",
                        forbiddenMsg
                    ),
                    resolvedGroupIds
                );

            resolvedGroupIds.Add(groupEntity.Id);
        }

        return (null, resolvedGroupIds.Distinct().ToList());
    }
}
