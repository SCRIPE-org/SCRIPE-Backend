using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Helpers;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for <see cref="BackfillFieldGroupStableKeysCommand"/> — Wave 6 row 6.5.
///
/// See the command for the expand/backfill/contract sequencing and why this is not a SQL migration.
///
/// UNIQUENESS SCOPE MATCHES THE INDEX EXACTLY
/// ------------------------------------------
/// Keys are de-duplicated per <c>(TenantId, EntityTypeKey)</c> — the same triple the unique index
/// uses, minus the key itself. Getting this wrong in either direction is silent: a narrower scope
/// leaves duplicates the contract migration then rejects, and a wider one appends suffixes nobody
/// needed and makes every exported key uglier than it has to be.
///
/// SOFT-DELETED ROWS ARE INCLUDED, AND THEY MUST BE
/// ------------------------------------------------
/// The unique index carries no filter, so a soft-deleted row still occupies its key. Skipping those
/// here would leave them NULL — which the contract migration cannot make NOT NULL — and would also
/// let a live row take a key the index considers taken.
/// </summary>
public sealed class BackfillFieldGroupStableKeysCommandHandler
    : IRequestHandler<
        BackfillFieldGroupStableKeysCommand,
        Result<FieldGroupStableKeyBackfillResult>
    >
{
    private readonly IFieldGroupRepository _fieldGroups;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    public BackfillFieldGroupStableKeysCommandHandler(
        IFieldGroupRepository fieldGroups,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _fieldGroups = fieldGroups;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result<FieldGroupStableKeyBackfillResult>> Handle(
        BackfillFieldGroupStableKeysCommand request,
        CancellationToken ct
    )
    {
        // Defence in depth: the endpoint is [PermissionRequired] + [OperationalUserOnly], and a cross-tenant
        // one-shot data operation re-checks server-side authority anyway -- the same idiom every prior
        // ops command in this module uses, and the reason ReconcileEntityFieldValuesQueryHandler had
        // to be retrofitted with one.
        if (
            !(
                _currentUser.IsSystemProtectedUser
                || (_currentUser.IsSuperUser && _currentUser.ClaimTenantId is null)
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["customFields.backfill.forbiddenNotSuperUser"]
            );
        }

        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.PlatformCrossTenant,
            "CustomFields.BackfillFieldGroupStableKeys"
        );

        // Ordered (CreatedAt, Id) by the repository, which is what makes the suffixes below stable
        // across runs and across environments.
        var groups = await _fieldGroups.GetAllIgnoringTenantIncludingDeletedAsync(ct);

        // Keyed by the uniqueness scope, seeded with every key that ALREADY exists so a backfilled
        // key can never collide with a hand-authored one.
        var takenByScope =
            new Dictionary<(Guid? TenantId, string EntityTypeKey), HashSet<string>>();

        foreach (var group in groups.Where(g => !string.IsNullOrEmpty(g.StableKey)))
        {
            Scope(takenByScope, group.TenantId, group.EntityTypeKey).Add(group.StableKey);
        }

        var assigned = 0;
        var collisions = 0;
        var alreadyHadKey = groups.Count(g => !string.IsNullOrEmpty(g.StableKey));

        foreach (var group in groups)
        {
            if (!string.IsNullOrEmpty(group.StableKey))
            {
                continue;
            }

            var taken = Scope(takenByScope, group.TenantId, group.EntityTypeKey);

            // The row's own id as the fallback seed, so two unusable labels in the same scope cannot
            // produce the same fallback.
            var candidate = StableKeySlugifier.Slugify(group.LabelEn, group.Id.ToString("N"));
            var unique = StableKeySlugifier.MakeUnique(candidate, taken);

            if (!string.Equals(unique, candidate, StringComparison.Ordinal))
            {
                collisions++;
            }

            group.StableKey = unique;
            taken.Add(unique);
            _fieldGroups.Update(group);
            assigned++;
        }

        // One SaveChanges. The table is a display-grouping table -- tens of rows per tenant, not the
        // value tables' unbounded counts -- so batching would add a partial-completion failure mode
        // for no benefit. If that assumption ever stops holding, the reported Examined count is where
        // it will show.
        if (assigned > 0)
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }

        return Result<FieldGroupStableKeyBackfillResult>.Success(
            new FieldGroupStableKeyBackfillResult(groups.Count, assigned, alreadyHadKey, collisions)
        );
    }

    private static HashSet<string> Scope(
        Dictionary<(Guid?, string), HashSet<string>> map,
        Guid? tenantId,
        string entityTypeKey
    )
    {
        var key = (tenantId, entityTypeKey);
        if (!map.TryGetValue(key, out var set))
        {
            // Ordinal, not OrdinalIgnoreCase: the column stores lowercase keys only (the slugifier
            // lowercases, and the create request's regex forbids uppercase), so a case-insensitive
            // set would be claiming to guard against something that cannot occur -- and would
            // disagree with the database index, which IS case-sensitive on PostgreSql.
            set = new HashSet<string>(StringComparer.Ordinal);
            map[key] = set;
        }
        return set;
    }
}
