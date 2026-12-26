using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using DataTransfer.Domain.Entities;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Shared fail-closed actor snapshot deserialization, queued-worker revalidation,
/// and non-escalating record-scope / BoundGrant clearance gates across DataExchange and Reporting.
/// </summary>
internal static class DataTransferSecurityHelper
{
    public static readonly JsonSerializerOptions JsonOpts = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var opts = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        opts.Converters.Add(new ReadOnlySetJsonConverterFactory());
        return opts;
    }

    private sealed class ReadOnlySetJsonConverterFactory : JsonConverterFactory
    {
        public override bool CanConvert(Type typeToConvert) =>
            typeToConvert.IsGenericType
            && typeToConvert.GetGenericTypeDefinition() == typeof(IReadOnlySet<>);

        public override JsonConverter? CreateConverter(
            Type typeToConvert,
            JsonSerializerOptions options
        )
        {
            var elementType = typeToConvert.GetGenericArguments()[0];
            var converterType = typeof(ReadOnlySetJsonConverter<>).MakeGenericType(elementType);
            return (JsonConverter?)Activator.CreateInstance(converterType);
        }

        private sealed class ReadOnlySetJsonConverter<T> : JsonConverter<IReadOnlySet<T>>
        {
            public override IReadOnlySet<T>? Read(
                ref Utf8JsonReader reader,
                Type typeToConvert,
                JsonSerializerOptions options
            )
            {
                if (reader.TokenType == JsonTokenType.Null)
                    return null;

                var set = JsonSerializer.Deserialize<HashSet<T>>(ref reader, options);
                return set is null ? null : set;
            }

            public override void Write(
                Utf8JsonWriter writer,
                IReadOnlySet<T> value,
                JsonSerializerOptions options
            ) => JsonSerializer.Serialize(writer, (IEnumerable<T>)value, options);
        }
    }

    public static DataTransferActorSnapshot? TryParseActorSnapshot(string? actorSnapshotJson)
    {
        if (string.IsNullOrWhiteSpace(actorSnapshotJson))
            return null;

        try
        {
            return JsonSerializer.Deserialize<DataTransferActorSnapshot>(
                actorSnapshotJson,
                JsonOpts
            );
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    public static bool HasPermission(ICurrentUser currentUser, string permission)
    {
        if (string.IsNullOrWhiteSpace(permission))
            return false;

        if (DataExchangeAmbientContext.Current is { } ambient)
        {
            if (ambient.IsSystemProtectedAdmin && !ambient.IsMembershipContext)
                return true;

            var effectivePerms = ambient.EffectivePermissions ?? ambient.Permissions;
            return effectivePerms.Contains(permission);
        }

        return currentUser.IsSystemProtectedAdmin || currentUser.HasPermission(permission);
    }

    public static (string ScopeEn, string ScopeAr) DescribeCallerScope(
        ICurrentUser currentUser,
        string permission,
        Guid tenantId
    )
    {
        if (currentUser.IsSystemProtectedAdmin)
            return ("All Tenant Records", "كافة سجلات المستأجر");

        var keys = BuildLookupKeys(permission);
        var scope = ResolveEffectiveRecordScope(
            currentUser.PermissionRecordScopes,
            currentUser.PermissionScopes,
            currentUser.BoundGrants,
            permission,
            keys,
            tenantId,
            DateTime.UtcNow
        );

        var hasRestrictedGrants =
            currentUser.BoundGrants is { Count: > 0 }
            && currentUser.BoundGrants.Any(g =>
                g.ActionCode.Equals(permission, StringComparison.OrdinalIgnoreCase)
                && (
                    !g.Provenance.ExpiresAtUtc.HasValue
                    || g.Provenance.ExpiresAtUtc.Value > DateTime.UtcNow
                )
                && g.TenantBinding.MatchesTenant(tenantId)
                && (!g.OrgConstraints.IsUnrestricted || !g.ResourceConstraints.IsUnrestricted)
            );

        if (hasRestrictedGrants)
        {
            return scope switch
            {
                RecordScopeKind.Own => ("Own & Grant-Scoped Records", "سجلاتي ونطاق المنح المحدد"),
                RecordScopeKind.Team or RecordScopeKind.ManagedTeams => (
                    "Team & Grant-Scoped Records",
                    "سجلات الفريق ونطاق المنح"
                ),
                RecordScopeKind.Branch
                or RecordScopeKind.Department
                or RecordScopeKind.OperationalUnit => (
                    "Branch / Unit Grant Scope",
                    "نطاق الفرع / الوحدة المحددة"
                ),
                RecordScopeKind.DirectReports or RecordScopeKind.ReportingTree => (
                    "Reporting Tree Grant Scope",
                    "نطاق الهيكل الإشرافي المحدد"
                ),
                _ => ("Grant-Scoped Records", "نطاق الصلاحيات المقيد"),
            };
        }

        return scope switch
        {
            RecordScopeKind.Own => ("Own Records Only", "سجلاتي فقط"),
            RecordScopeKind.Team or RecordScopeKind.ManagedTeams => (
                "Team / Department Scope",
                "نطاق الفريق / القسم"
            ),
            RecordScopeKind.Branch
            or RecordScopeKind.Department
            or RecordScopeKind.OperationalUnit => (
                "Branch / Operational Unit Scope",
                "نطاق الفرع / الوحدة التشغيلية"
            ),
            RecordScopeKind.DirectReports or RecordScopeKind.ReportingTree => (
                "Reporting Tree Scope",
                "نطاق الهيكل الإشرافي"
            ),
            _ => ("All Tenant Records", "كافة سجلات المستأجر"),
        };
    }

    public static async Task<(
        bool IsAuthorized,
        DataTransferActorSnapshot Snapshot,
        string? DenialReason
    )> RevalidateQueuedActorAsync(
        DataTransferJob job,
        DataTransferActorSnapshot snapshot,
        IUserInfoResolver? adminInfoResolver,
        IAccountRevocationCache? accountRevocationCache,
        ITenantInfoResolver? tenantInfoResolver,
        IPersonalAccessTokenAuthenticator? patAuthenticator,
        ITenantMembershipContextResolver? membershipContextResolver,
        IAdminPermissionCache? adminPermissionCache,
        IScopeGrantResolver? scopeGrantResolver,
        CancellationToken ct
    )
    {
        if (snapshot.UserId == Guid.Empty)
            return (false, snapshot, "Queued job is missing a valid initiating actor identity.");

        if (adminInfoResolver is null)
        {
            return (
                false,
                snapshot,
                "Active-admin resolver is unavailable; failing closed for queued job revalidation."
            );
        }

        if (!await adminInfoResolver.IsActiveUserAsync(snapshot.UserId, ct))
            return (false, snapshot, "Initiating actor account is inactive or deleted.");

        if (accountRevocationCache is null)
        {
            return (
                false,
                snapshot,
                "Account revocation cache is unavailable; failing closed for queued job revalidation."
            );
        }

        var tokenIssuedAt = snapshot.TokenIssuedAtUtc ?? snapshot.CapturedAtUtc ?? job.CreatedAt;
        if (await accountRevocationCache.IsTokenRevokedAsync(snapshot.UserId, tokenIssuedAt, ct))
            return (false, snapshot, "Initiating actor tokens have been revoked.");

        if (
            !string.IsNullOrWhiteSpace(snapshot.TokenJti)
            && await accountRevocationCache.IsJtiRevokedAsync(snapshot.TokenJti, ct)
        )
        {
            return (false, snapshot, "Initiating actor session token has been revoked.");
        }

        var jobTenantId = job.TenantId;
        var effectiveSnapshot = snapshot;
        if (jobTenantId.HasValue)
        {
            if (
                effectiveSnapshot.ContextTenantId.HasValue
                && effectiveSnapshot.ContextTenantId.Value != jobTenantId.Value
            )
            {
                return (
                    false,
                    snapshot,
                    "Queued job tenant does not match the initiating actor context."
                );
            }

            if (
                !effectiveSnapshot.IsMembershipContext
                && effectiveSnapshot.ClaimTenantId.HasValue
                && effectiveSnapshot.ClaimTenantId.Value != jobTenantId.Value
            )
            {
                return (
                    false,
                    snapshot,
                    "Queued job tenant does not match the initiating actor home tenant."
                );
            }

            if (jobTenantId.Value != Guid.Empty)
            {
                if (tenantInfoResolver is null)
                {
                    return (
                        false,
                        snapshot,
                        "Tenant info resolver is unavailable; failing closed for queued job revalidation."
                    );
                }

                var tenantInfo = await tenantInfoResolver.GetByIdAsync(jobTenantId.Value, ct);
                if (
                    tenantInfo is null
                    || tenantInfo.IsDeleted
                    || !tenantInfo.IsActive
                    || tenantInfo.IsSuspended
                )
                {
                    return (false, snapshot, "Target tenant is inactive, suspended, or deleted.");
                }
            }

            if (effectiveSnapshot.ContextTenantId != jobTenantId)
                effectiveSnapshot = effectiveSnapshot with { ContextTenantId = jobTenantId };
        }
        else if (effectiveSnapshot.IsMembershipContext || effectiveSnapshot.ClaimTenantId.HasValue)
        {
            return (
                false,
                snapshot,
                "Tenant-scoped or membership-scoped actors cannot execute platform-level jobs."
            );
        }

        if (effectiveSnapshot.IsPersonalAccessToken)
        {
            if (patAuthenticator is null)
            {
                return (
                    false,
                    snapshot,
                    "PAT authenticator is unavailable; failing closed for queued job revalidation."
                );
            }

            if (!effectiveSnapshot.PatId.HasValue || effectiveSnapshot.PatId.Value == Guid.Empty)
            {
                return (
                    false,
                    snapshot,
                    "Queued PAT-authenticated job is missing a valid token identifier."
                );
            }

            if (!await patAuthenticator.IsTokenActiveAsync(effectiveSnapshot.PatId.Value, ct))
                return (false, snapshot, "Personal access token has been revoked or expired.");
        }

        if (effectiveSnapshot.IsMembershipContext)
        {
            if (!jobTenantId.HasValue || jobTenantId.Value == Guid.Empty)
                return (false, snapshot, "Membership-scoped job requires a valid target tenant.");

            if (membershipContextResolver is null)
            {
                return (
                    false,
                    snapshot,
                    "Membership context resolver is unavailable; failing closed for queued job revalidation."
                );
            }

            var membership = await membershipContextResolver.ResolveAsync(
                effectiveSnapshot.UserId,
                jobTenantId.Value,
                ct
            );
            if (membership is null)
            {
                return (
                    false,
                    snapshot,
                    "Actor membership access in target tenant has been revoked."
                );
            }

            var snapshotPerms = ToCaseInsensitiveSet(
                effectiveSnapshot.EffectivePermissions ?? effectiveSnapshot.Permissions
            );
            var livePerms = ToCaseInsensitiveSet(membership.Permissions);
            var intersectedPerms = IntersectPermissions(snapshotPerms, livePerms);

            effectiveSnapshot = effectiveSnapshot with
            {
                Roles = membership.Roles,
                Permissions = intersectedPerms,
                EffectivePermissions = intersectedPerms,
                PermissionScopes = IntersectPermissionScopes(
                    effectiveSnapshot.PermissionScopes,
                    membership.PermissionScopes
                ),
                PermissionRecordScopes = IntersectRecordScopes(
                    effectiveSnapshot.PermissionRecordScopes,
                    membership.PermissionRecordScopes
                ),
                BoundGrants = IntersectBoundGrants(
                    effectiveSnapshot.BoundGrants,
                    membership.BoundGrants,
                    jobTenantId
                ),
                RestrictedFields = MergeRestrictedFields(
                    effectiveSnapshot.RestrictedFields,
                    membership.RestrictedFields
                ),
                IsSystemProtectedAdmin = false,
                CanViewSensitiveCustomFields = intersectedPerms.Contains(
                    "custom-fields.view-sensitive"
                ),
            };

            return (true, effectiveSnapshot, null);
        }

        if (adminPermissionCache is null)
        {
            return (
                false,
                snapshot,
                "Admin permission cache is unavailable; failing closed for queued job revalidation."
            );
        }

        var livePermsRaw = await adminPermissionCache.GetPermissionsAsync(
            effectiveSnapshot.UserId,
            ct
        );
        var liveProtected = await adminPermissionCache.GetIsSystemProtectedAdminAsync(
            effectiveSnapshot.UserId,
            ct
        );
        var liveRestricted = await adminPermissionCache.GetRestrictedFieldsAsync(
            effectiveSnapshot.UserId,
            ct
        );
        var liveScopes = await adminPermissionCache.GetPermissionScopesAsync(
            effectiveSnapshot.UserId,
            ct
        );
        var liveRecordScopes = await adminPermissionCache.GetPermissionRecordScopesAsync(
            effectiveSnapshot.UserId,
            ct
        );
        var liveBoundGrants = await adminPermissionCache.GetBoundGrantsAsync(
            effectiveSnapshot.UserId,
            ct
        );

        var adminSnapshotPerms = ToCaseInsensitiveSet(
            effectiveSnapshot.EffectivePermissions ?? effectiveSnapshot.Permissions
        );
        var adminLivePerms = ToCaseInsensitiveSet(livePermsRaw);
        var adminIntersectedPerms = IntersectPermissions(adminSnapshotPerms, adminLivePerms);
        var stillProtected = effectiveSnapshot.IsSystemProtectedAdmin && liveProtected;

        var refreshedScopes = IntersectPermissionScopes(
            effectiveSnapshot.PermissionScopes,
            liveScopes
        );
        var refreshedRecordScopes = IntersectRecordScopes(
            effectiveSnapshot.PermissionRecordScopes,
            liveRecordScopes
        );

        if (scopeGrantResolver is not null)
        {
            foreach (var perm in adminIntersectedPerms)
            {
                var activeGrant = await scopeGrantResolver.GetActiveGrantAsync(
                    effectiveSnapshot.UserId,
                    perm,
                    ct
                );
                if (
                    activeGrant is not null
                    && (
                        !activeGrant.ExpiresAt.HasValue
                        || activeGrant.ExpiresAt.Value > DateTime.UtcNow
                    )
                )
                {
                    if (!string.IsNullOrWhiteSpace(activeGrant.Scope))
                    {
                        refreshedScopes = IntersectPermissionScopes(
                            refreshedScopes,
                            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                            {
                                [perm] = activeGrant.Scope,
                            }
                        );
                    }

                    if (!string.IsNullOrWhiteSpace(activeGrant.RecordScope))
                    {
                        refreshedRecordScopes = IntersectRecordScopes(
                            refreshedRecordScopes,
                            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                            {
                                [perm] = activeGrant.RecordScope,
                            }
                        );
                    }
                }
            }
        }

        effectiveSnapshot = effectiveSnapshot with
        {
            IsSystemProtectedAdmin = stillProtected,
            Permissions = adminIntersectedPerms,
            EffectivePermissions = adminIntersectedPerms,
            RestrictedFields = MergeRestrictedFields(
                effectiveSnapshot.RestrictedFields,
                liveRestricted
            ),
            PermissionScopes = refreshedScopes,
            PermissionRecordScopes = refreshedRecordScopes,
            BoundGrants = IntersectBoundGrants(
                effectiveSnapshot.BoundGrants,
                liveBoundGrants,
                jobTenantId
            ),
            CanViewSensitiveCustomFields =
                stillProtected || adminIntersectedPerms.Contains("custom-fields.view-sensitive"),
        };

        return (true, effectiveSnapshot, null);
    }

    public static bool RequiresCreatorScopedAccess(
        ICurrentUser currentUser,
        IReadOnlyList<string> permissionCodes,
        Guid tenantId
    )
    {
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "datatransfer.jobs",
            "datatransfer.jobs.view",
            "datatransfer",
        };
        foreach (var perm in permissionCodes)
        {
            if (string.IsNullOrWhiteSpace(perm))
                continue;
            candidates.Add(perm);
            var norm = PermissionResourceNormalizer.ExtractResource(perm);
            if (!string.IsNullOrEmpty(norm))
                candidates.Add(norm);
        }

        if (
            HasRestrictedRecordScope(currentUser.PermissionRecordScopes, candidates)
            || HasRestrictedRecordScope(currentUser.PermissionScopes, candidates)
        )
        {
            return true;
        }

        if (currentUser.BoundGrants is { Count: > 0 })
        {
            var now = DateTime.UtcNow;
            var relevantActions = new HashSet<string>(
                permissionCodes,
                StringComparer.OrdinalIgnoreCase
            )
            {
                "datatransfer.jobs.view",
            };

            foreach (var action in relevantActions)
            {
                var grantsForAction = currentUser
                    .BoundGrants.Where(g =>
                        g.ActionCode.Equals(action, StringComparison.OrdinalIgnoreCase)
                        && (
                            !g.Provenance.ExpiresAtUtc.HasValue
                            || g.Provenance.ExpiresAtUtc.Value > now
                        )
                        && g.TenantBinding.MatchesTenant(tenantId)
                    )
                    .ToList();

                if (
                    grantsForAction.Count > 0
                    && !grantsForAction.Any(g =>
                        g.RecordScope == RecordScopeKind.TenantAll
                        && g.OrgConstraints.IsUnrestricted
                        && g.ResourceConstraints.IsUnrestricted
                    )
                )
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static Result ValidateCallerScopeAndGrantClearance(
        ICurrentUser currentUser,
        DataTransferActorSnapshot creatorSnapshot,
        IReadOnlyList<string> permissionCodes,
        Guid tenantId
    )
    {
        var now = DateTime.UtcNow;
        var actionCodesToCheck = new HashSet<string>(
            permissionCodes,
            StringComparer.OrdinalIgnoreCase
        )
        {
            "datatransfer.jobs.view",
        };

        foreach (var perm in actionCodesToCheck)
        {
            if (string.IsNullOrWhiteSpace(perm))
                continue;

            var keys = BuildLookupKeys(perm);
            var creatorScope = ResolveEffectiveRecordScope(
                creatorSnapshot.PermissionRecordScopes,
                creatorSnapshot.PermissionScopes,
                creatorSnapshot.BoundGrants,
                perm,
                keys,
                tenantId,
                now
            );
            var callerScope = ResolveEffectiveRecordScope(
                currentUser.PermissionRecordScopes,
                currentUser.PermissionScopes,
                currentUser.BoundGrants,
                perm,
                keys,
                tenantId,
                now
            );

            if (
                creatorScope.HasValue
                && callerScope.HasValue
                && !BoundGrantEvaluator.ScopeDominates(callerScope.Value, creatorScope.Value)
            )
            {
                return Result.Failure(
                    Error.Forbidden(
                        "DataTransfer.Forbidden",
                        "Caller record scope is narrower than the scope held when the artifact was created."
                    )
                );
            }

            if (
                !creatorScope.HasValue
                && callerScope.HasValue
                && callerScope.Value != RecordScopeKind.TenantAll
            )
            {
                return Result.Failure(
                    Error.Forbidden(
                        "DataTransfer.Forbidden",
                        "Caller record scope is narrower than the scope held when the artifact was created."
                    )
                );
            }
        }

        if (creatorSnapshot.BoundGrants is { Count: > 0 })
        {
            foreach (
                var creatorGrant in creatorSnapshot.BoundGrants.Where(g =>
                    actionCodesToCheck.Contains(g.ActionCode)
                    && g.TenantBinding.MatchesTenant(tenantId)
                )
            )
            {
                var callerGrants =
                    currentUser
                        .BoundGrants?.Where(g =>
                            g.ActionCode.Equals(
                                creatorGrant.ActionCode,
                                StringComparison.OrdinalIgnoreCase
                            )
                            && (
                                !g.Provenance.ExpiresAtUtc.HasValue
                                || g.Provenance.ExpiresAtUtc.Value > now
                            )
                            && g.TenantBinding.MatchesTenant(tenantId)
                        )
                        .ToList()
                    ?? [];

                var covered = callerGrants.Any(callerGrant =>
                    BoundGrantEvaluator.ScopeDominates(
                        callerGrant.RecordScope,
                        creatorGrant.RecordScope
                    )
                    && callerGrant.OrgConstraints.IsSupersetOf(creatorGrant.OrgConstraints)
                    && callerGrant.ResourceConstraints.IsSupersetOf(
                        creatorGrant.ResourceConstraints
                    )
                );

                if (!covered)
                {
                    return Result.Failure(
                        Error.Forbidden(
                            "DataTransfer.Forbidden",
                            "Caller organizational or record-scope grants are narrower than when the artifact was created."
                        )
                    );
                }
            }
        }

        return Result.Success();
    }

    private static List<string> BuildLookupKeys(string permission)
    {
        var keys = new List<string> { permission };
        var norm = PermissionResourceNormalizer.ExtractResource(permission);
        if (!string.IsNullOrEmpty(norm))
            keys.Add(norm);
        keys.Add("datatransfer.jobs.view");
        keys.Add("datatransfer.jobs");
        keys.Add("datatransfer");
        return keys;
    }

    private static bool HasRestrictedRecordScope(
        IReadOnlyDictionary<string, string>? scopes,
        HashSet<string> normalizedCandidates
    )
    {
        if (scopes is null || scopes.Count == 0)
            return false;

        foreach (var (key, value) in scopes)
        {
            var normalizedKey = PermissionResourceNormalizer.ExtractResource(key);
            if (
                !normalizedCandidates.Contains(key)
                && (
                    string.IsNullOrEmpty(normalizedKey)
                    || !normalizedCandidates.Contains(normalizedKey)
                )
            )
            {
                continue;
            }

            if (RecordScopeNames.TryParse(value, out var kind) && kind != RecordScopeKind.TenantAll)
                return true;
        }

        return false;
    }

    private static RecordScopeKind? ResolveEffectiveRecordScope(
        IReadOnlyDictionary<string, string>? recordScopes,
        IReadOnlyDictionary<string, string>? permissionScopes,
        IReadOnlyList<BoundGrant>? boundGrants,
        string permission,
        List<string> lookupKeys,
        Guid tenantId,
        DateTime now
    )
    {
        RecordScopeKind? mapScope = null;
        foreach (var dict in new[] { recordScopes, permissionScopes })
        {
            if (dict is null || dict.Count == 0)
                continue;

            foreach (var key in lookupKeys)
            {
                if (
                    dict.TryGetValue(key, out var raw)
                    && RecordScopeNames.TryParse(raw, out var parsed)
                )
                {
                    mapScope = mapScope.HasValue
                        ? (
                            BoundGrantEvaluator.ScopeDominates(mapScope.Value, parsed)
                                ? parsed
                                : mapScope.Value
                        )
                        : parsed;
                    break;
                }
            }
        }

        RecordScopeKind? grantScope = null;
        if (boundGrants is { Count: > 0 })
        {
            var matching = boundGrants
                .Where(g =>
                    g.ActionCode.Equals(permission, StringComparison.OrdinalIgnoreCase)
                    && (
                        !g.Provenance.ExpiresAtUtc.HasValue || g.Provenance.ExpiresAtUtc.Value > now
                    )
                    && g.TenantBinding.MatchesTenant(tenantId)
                )
                .ToList();

            if (matching.Count > 0)
            {
                grantScope = matching.Any(g => g.RecordScope == RecordScopeKind.TenantAll)
                    ? RecordScopeKind.TenantAll
                    : matching[0].RecordScope;
                foreach (var g in matching.Skip(1))
                {
                    if (BoundGrantEvaluator.ScopeDominates(g.RecordScope, grantScope.Value))
                        grantScope = g.RecordScope;
                }
            }
        }

        if (mapScope.HasValue && grantScope.HasValue)
        {
            return BoundGrantEvaluator.ScopeDominates(mapScope.Value, grantScope.Value)
                ? grantScope.Value
                : mapScope.Value;
        }

        return grantScope ?? mapScope;
    }

    private static HashSet<string> ToCaseInsensitiveSet(IEnumerable<string>? source) =>
        source is null
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(source, StringComparer.OrdinalIgnoreCase);

    private static HashSet<string> IntersectPermissions(
        IReadOnlySet<string> snapshotPerms,
        IReadOnlySet<string> livePerms
    )
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var perm in livePerms)
        {
            if (snapshotPerms.Contains(perm))
                result.Add(perm);
        }
        return result;
    }

    private static Dictionary<string, string>? IntersectPermissionScopes(
        IReadOnlyDictionary<string, string>? snapshotScopes,
        IReadOnlyDictionary<string, string>? liveScopes
    )
    {
        if (snapshotScopes is null && liveScopes is null)
            return null;

        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (liveScopes is not null)
        {
            foreach (var (key, value) in liveScopes)
                merged[key] = value;
        }

        if (snapshotScopes is not null)
        {
            foreach (var (key, value) in snapshotScopes)
            {
                if (!merged.TryGetValue(key, out var existing))
                {
                    merged[key] = value;
                }
                else if (string.Equals(value, "own", StringComparison.OrdinalIgnoreCase))
                {
                    merged[key] = "own";
                }
                else if (
                    !string.Equals(existing, "own", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(value, "team", StringComparison.OrdinalIgnoreCase)
                )
                {
                    merged[key] = "team";
                }
            }
        }

        return merged;
    }

    private static Dictionary<string, string>? IntersectRecordScopes(
        IReadOnlyDictionary<string, string>? snapshotScopes,
        IReadOnlyDictionary<string, string>? liveScopes
    )
    {
        if (snapshotScopes is null && liveScopes is null)
            return null;

        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (liveScopes is not null)
        {
            foreach (var (key, value) in liveScopes)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    merged[key] = value;
            }
        }

        if (snapshotScopes is not null)
        {
            foreach (var (key, snapValue) in snapshotScopes)
            {
                if (string.IsNullOrWhiteSpace(snapValue))
                    continue;

                if (!merged.TryGetValue(key, out var liveValue))
                {
                    merged[key] = snapValue;
                    continue;
                }

                if (
                    RecordScopeNames.TryParse(snapValue, out var snapKind)
                    && RecordScopeNames.TryParse(liveValue, out var liveKind)
                )
                {
                    var chosen = BoundGrantEvaluator.ScopeDominates(snapKind, liveKind)
                        ? liveKind
                        : snapKind;
                    merged[key] = RecordScopeNames.ToCanonicalString(chosen);
                }
                else if (
                    string.Equals(
                        snapValue,
                        RecordScopeNames.Own,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    merged[key] = RecordScopeNames.Own;
                }
            }
        }

        return merged.Count == 0 ? null : merged;
    }

    private static IReadOnlyList<BoundGrant>? IntersectBoundGrants(
        IReadOnlyList<BoundGrant>? snapshotGrants,
        IReadOnlyList<BoundGrant>? liveGrants,
        Guid? targetTenantId
    )
    {
        if (snapshotGrants is null && (liveGrants is null || liveGrants.Count == 0))
            return null;

        var now = DateTime.UtcNow;
        var activeLive = liveGrants
            ?.Where(g =>
                (!g.Provenance.ExpiresAtUtc.HasValue || g.Provenance.ExpiresAtUtc.Value > now)
                && (
                    !targetTenantId.HasValue
                    || targetTenantId.Value == Guid.Empty
                    || g.TenantBinding.MatchesTenant(targetTenantId.Value)
                )
            )
            .ToList();

        if (liveGrants is null || liveGrants.Count == 0)
            return snapshotGrants;

        if (activeLive is not { Count: > 0 })
            return [];

        if (snapshotGrants is not { Count: > 0 })
            return activeLive;

        var result = new List<BoundGrant>();
        var liveByAction = activeLive
            .GroupBy(g => g.ActionCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        foreach (var snap in snapshotGrants)
        {
            if (!liveByAction.TryGetValue(snap.ActionCode, out var liveList))
                continue;

            foreach (var live in liveList)
            {
                var org = snap.OrgConstraints.Intersect(live.OrgConstraints);
                var res = snap.ResourceConstraints.Intersect(live.ResourceConstraints);
                if (org.IsUnsatisfiable || res.IsUnsatisfiable)
                    continue;

                var recordScope = BoundGrantEvaluator.ScopeDominates(
                    snap.RecordScope,
                    live.RecordScope
                )
                    ? live.RecordScope
                    : snap.RecordScope;

                var tenantBinding =
                    (int)live.TenantBinding.Kind <= (int)snap.TenantBinding.Kind
                        ? live.TenantBinding
                        : snap.TenantBinding;

                result.Add(
                    live with
                    {
                        TenantBinding = tenantBinding,
                        RecordScope = recordScope,
                        OrgConstraints = org,
                        ResourceConstraints = res,
                        CeilingApplied = snap.CeilingApplied || live.CeilingApplied,
                        AllowsRestrictedResourceOverride =
                            snap.AllowsRestrictedResourceOverride
                            && live.AllowsRestrictedResourceOverride,
                    }
                );
            }
        }

        return result;
    }

    private static Dictionary<string, List<string>>? MergeRestrictedFields(
        IReadOnlyDictionary<string, List<string>>? snapshotRestricted,
        IReadOnlyDictionary<string, List<string>>? liveRestricted
    )
    {
        if (snapshotRestricted is null && liveRestricted is null)
            return null;

        var merged = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        static void AddEntries(
            Dictionary<string, HashSet<string>> target,
            IReadOnlyDictionary<string, List<string>>? source
        )
        {
            if (source is null)
                return;

            foreach (var (resource, fields) in source)
            {
                var canonical = PermissionResourceNormalizer.ExtractResource(resource);
                var key = string.IsNullOrEmpty(canonical) ? resource : canonical;
                if (!target.TryGetValue(key, out var set))
                {
                    set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    target[key] = set;
                }
                foreach (var field in fields)
                {
                    if (!string.IsNullOrWhiteSpace(field))
                        set.Add(field);
                }
            }
        }

        AddEntries(merged, snapshotRestricted);
        AddEntries(merged, liveRestricted);

        return merged.ToDictionary(
            kv => kv.Key,
            kv => kv.Value.ToList(),
            StringComparer.OrdinalIgnoreCase
        );
    }
}
