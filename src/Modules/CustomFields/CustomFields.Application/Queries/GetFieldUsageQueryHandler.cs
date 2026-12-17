using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using CustomFields.Application.DTOs;
using CustomFields.Application.Helpers;
using CustomFields.Application.Services;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for <see cref="GetFieldUsageQuery"/> — Wave 6 row 6.3.
///
/// FRAMED AS DATA INTEGRITY, NOT AUTHORIZATION
/// -------------------------------------------
/// The row is described as "gated deletion", and that phrase can mean two different things with two
/// different verdicts. As an authorization gate — "only a caller with permission X may force-delete a
/// field in use" — it would ship unprovable, because no integration test in any module currently
/// exercises the ASP.NET authorization pipeline. As a data-integrity refusal — "this definition holds
/// 4,102 values across 3 entity types; delete anyway?" — it is testable, cheap, and answers the
/// question an admin actually has. This is the second one. An implementer must not drift into the
/// first because the word "gated" suggested it.
///
/// WHY THE COUNTS COME FROM A SHARED PROBE
/// ---------------------------------------
/// The delete handler's refusal quotes the same numbers this page shows, from the same
/// <see cref="IFieldUsageProbe"/>. Two independent count implementations would eventually disagree,
/// and then the refusal message would describe data neither table holds.
///
/// PLATFORM-OWNED FIELDS: COUNTED CROSS-TENANT, DISPLAYED CAREFULLY
/// ---------------------------------------------------------------
/// A platform-owned field is inherited by every tenant, so its values belong to tenants while the
/// definition belongs to nobody. A tenant-scoped count therefore returns roughly zero while thousands
/// of rows exist. Only a Super Admin gets the platform-wide figure; a tenant admin gets their own
/// tenant's count, correctly labelled as such, because "how many of MY records use this field" is a
/// legitimate question and the answer must not be mistaken for a total.
/// </summary>
public sealed class GetFieldUsageQueryHandler
    : IRequestHandler<GetFieldUsageQuery, Result<FieldUsageResponse>>
{
    private readonly ICustomFieldRepository _fields;
    private readonly IFieldUsageProbe _usage;
    private readonly IFieldVisibilityRuleLoader _ruleLoader;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    public GetFieldUsageQueryHandler(
        ICustomFieldRepository fields,
        IFieldUsageProbe usage,
        IFieldVisibilityRuleLoader ruleLoader,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _fields = fields;
        _usage = usage;
        _ruleLoader = ruleLoader;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result<FieldUsageResponse>> Handle(
        GetFieldUsageQuery request,
        CancellationToken ct
    )
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("customField") }]
            );
        }

        var field = await _fields.GetByIdAsync(decrypted.Value, ct);
        if (field is null || field.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        // Platform-wide only for a Super Admin. Note this is NOT the history endpoint's rule: there,
        // a platform field's history is refused outright because it discloses platform-operator
        // activity. Here a tenant admin gets a real, useful, correctly-labelled answer about their
        // own data -- a count of their own rows discloses nothing about anyone else.
        var usePlatformWide = field.TenantId is null && _currentUser.IsSuperAdmin;
        using var rlsScope =
            usePlatformWide
            && !_currentUser.TenantId.HasValue
            && (
                _currentUser.IsSystemProtectedAdmin
                || (_currentUser.IsSuperAdmin && _currentUser.ClaimTenantId is null)
            )
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "CustomFields.GetFieldUsage.ProbePlatformWide"
                )
                : null;
        var snapshot = usePlatformWide
            ? await _usage.ProbePlatformWideAsync(field, ct)
            : await _usage.ProbeCallerScopedAsync(field, ct);

        var (rulesHiding, dependents) = await CountRuleImpactAsync(field, ct);

        return Result<FieldUsageResponse>.Success(
            new FieldUsageResponse(
                TotalValueCount: snapshot.TotalValueCount,
                ByEntityType: snapshot
                    .ByEntityType.Select(r => new FieldUsageByEntityTypeResponse(
                        r.EntityTypeKey,
                        r.Count
                    ))
                    .ToList(),
                LegacyValueCount: snapshot.LegacyValueCount,
                OptionCount: CustomFieldOptionsParser.ParseOptions(field.Options).Length,
                RulesHidingThisField: rulesHiding,
                FieldsDependingOnThisField: dependents,
                IsPlatformOwned: snapshot.IsPlatformOwned,
                IsPlatformWideScope: snapshot.IsPlatformWideScope,
                AffectedTenantCount: snapshot.AffectedTenantCount,
                // Read off the snapshot rather than re-derived from the response's own counts, so this
                // flag and the delete handler's refusal are decided by one expression.
                WouldDestroyDataOnDelete: snapshot.HasValues
            )
        );
    }

    /// <summary>
    /// How many rules hide this field, and how many other fields hang off it.
    ///
    /// <para>
    /// The second number needs the expression parsed: a rule stores its target as a
    /// <c>FieldVersionId</c> but its operand as a field KEY inside the payload, so there is no query
    /// that can answer "which rules read this field". Same walk
    /// <c>UpdateCustomFieldCommandHandler</c> already performs before refusing a deactivation, and
    /// deliberately the same comparison — <c>OrdinalIgnoreCase</c> — so the count shown here can
    /// never disagree with the refusal that follows.
    /// </para>
    /// </summary>
    private async Task<(int RulesHiding, int Dependents)> CountRuleImpactAsync(
        Domain.Entities.CustomField field,
        CancellationToken ct
    )
    {
        var siblings = await _fields.GetActiveByEntityTypeAsync(field.EntityTypeKey, ct);
        var rules = await _ruleLoader.LoadAsync(siblings, null, ct);
        if (rules.Count == 0)
        {
            return (0, 0);
        }

        var rulesHiding = rules.Count(r =>
            string.Equals(r.TargetFieldKey, field.Key, StringComparison.OrdinalIgnoreCase)
        );

        // Distinct TARGET keys, not rule count: two rules hiding the same field are one field that
        // would disappear, and an admin is deciding about fields, not rows.
        var dependents = rules
            .Where(r =>
                FieldVisibilityExpression.TryParse(r.ExpressionJson, out var expression, out _)
                && string.Equals(
                    expression!.VisibleWhen.FieldKey,
                    field.Key,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            .Select(r => r.TargetFieldKey)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        return (rulesHiding, dependents);
    }
}
