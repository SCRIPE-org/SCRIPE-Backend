using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Commands;

using SourceEntity = CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Handler for BackfillFieldDefinitionsCommand -- Wave 1 Step 1.2 (Backfill,
/// definitions-only; design spec §8, ruled in
/// reports/SCRIPE_CustomFields_Wave1_Step1.2_Backfill_Pre_Plan_Analysis.md §7,
/// ruling D1). Populates FieldDefinition + FieldVersion + FieldOption from
/// every live CustomField, across all 5 value types. EntityFieldValue (the
/// actual values) is explicitly out of scope for this handler -- it ships
/// folded into Step 1.3 (dual-write) as one atomic unit instead, so no
/// interval ever exists where the new value table is stale against live
/// writes (see the same document's D1 ruling for the full reasoning).
///
/// Idempotent by construction (D2): FieldDefinition.Id is the source
/// CustomField.Id reused verbatim, so a re-run's only idempotency check is a
/// single id-existence lookup -- no lineage column needed, no schema re-open.
///
/// Each source row is processed in its OWN DI scope, mirroring
/// AuditService.WriteLogAsync's proven "_scopeFactory.CreateScope()" idiom in
/// this exact codebase (Core.Infrastructure/Services/AuditService.cs) -- a
/// failure on one definition cannot poison another's EF change tracker, and
/// the scope's DbContext (and its connection) is disposed either way. Because
/// this handler is invoked from within a live HTTP request (Task 6's
/// controller), IHttpContextAccessor's ambient HttpContext still flows into
/// each inner scope via AsyncLocal -- ICurrentUser inside the inner scope
/// resolves to the SAME real caller, so CreatedBy/CreatedAt on the backfilled
/// rows are stamped correctly. This is a genuinely different situation from
/// SoftDeleteCleanupJob's own use of IgnoreQueryFilters, which runs from a
/// true background job with no originating HttpContext at all.
///
/// Tracked EF writes are used deliberately, not raw SQL/ExecuteUpdate -- at
/// this step's low volume (definitions, not values) the resulting per-row
/// AuditLog trail is an accepted, even desirable, feature: real traceable
/// provenance for a schema-shape backfill (D4). Re-check this call before
/// running against an environment with a materially higher definition count
/// than whatever D10 measured at plan time -- if per-row AuditLog cost proves
/// unacceptable at real scale, the mechanism (not the schema/idempotency
/// design) is what would need to change.
/// </summary>
public sealed class BackfillFieldDefinitionsCommandHandler
    : IRequestHandler<BackfillFieldDefinitionsCommand, Result<BackfillFieldDefinitionsResult>>
{
    private readonly ICustomFieldRepository _customFields;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly ICurrentUser _currentUser;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BackfillFieldDefinitionsCommandHandler> _logger;
    private readonly ILocalizer _l;
    private readonly IFieldDefinitionBundleBuilder _bundleBuilder;
    private readonly IRlsElevationScope? _rlsElevation;

    public BackfillFieldDefinitionsCommandHandler(
        ICustomFieldRepository customFields,
        IFieldDefinitionRepository fieldDefinitions,
        ICurrentUser currentUser,
        IServiceScopeFactory scopeFactory,
        ILogger<BackfillFieldDefinitionsCommandHandler> logger,
        ILocalizer localizer,
        IFieldDefinitionBundleBuilder bundleBuilder,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _customFields = customFields;
        _fieldDefinitions = fieldDefinitions;
        _currentUser = currentUser;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _l = localizer;
        _bundleBuilder = bundleBuilder;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result<BackfillFieldDefinitionsResult>> Handle(
        BackfillFieldDefinitionsCommand request,
        CancellationToken ct
    )
    {
        // Defense in depth: the endpoint is [PermissionRequired] + [OperationalUserOnly],
        // but a dangerous one-shot data operation re-checks server-side
        // authority in the handler too -- same idiom CreateCustomFieldCommandHandler
        // uses for its IsGlobal flag (CreateCustomFieldCommandHandler.cs:65-68),
        // never trusting an attribute alone for something this consequential.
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
            "CustomFields.BackfillFieldDefinitions"
        );

        // D6/H7: live rows only (IsDeleted excluded by the repository's own
        // AsNoTrackingIgnoreFilters(); IsActive=false is deliberately included),
        // across ALL tenants (IgnoreQueryFilters -- this is a deliberate
        // cross-tenant sweep by design, not a bug).
        var sourceFields = await _customFields.GetAllLiveIgnoringTenantAsync(ct);

        // D2: the whole idempotency check is one id-existence lookup against
        // the already-backfilled FieldDefinitions -- FieldVersion and
        // FieldOption are always created together with their parent
        // FieldDefinition in the same per-definition scope below, so "does
        // this FieldDefinition.Id already exist" is sufficient to know the
        // whole bundle was already migrated for that source row.
        var alreadyMigrated = (
            await _fieldDefinitions.GetAllIdsIgnoringTenantAsync(ct)
        ).ToHashSet();

        var created = 0;
        var skipped = 0;
        var optionsCreated = 0;
        var failures = new List<BackfillFailureDetail>();

        foreach (var source in sourceFields)
        {
            if (alreadyMigrated.Contains(source.Id))
            {
                skipped++;
                continue;
            }

            try
            {
                var optionsAdded = await BackfillOneDefinitionAsync(source, ct);
                created++;
                optionsCreated += optionsAdded;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Backfill failed for CustomField {CustomFieldId} (tenant {TenantId}, entity type {EntityTypeKey}, key {Key})",
                    source.Id,
                    source.TenantId,
                    source.EntityTypeKey,
                    source.Key
                );
                failures.Add(
                    new BackfillFailureDetail(
                        source.Id,
                        source.TenantId,
                        source.EntityTypeKey,
                        source.Key,
                        ex.GetBaseException().Message
                    )
                );
            }
        }

        return new BackfillFieldDefinitionsResult(
            SourceFieldsScanned: sourceFields.Count,
            DefinitionsCreated: created,
            DefinitionsSkippedAlreadyMigrated: skipped,
            OptionsCreated: optionsCreated,
            DefinitionsFailed: failures.Count,
            Failures: failures
        );
    }

    /// <summary>
    /// One FieldDefinition, one FieldVersion, its FieldOptions (if any), one
    /// SaveChangesAsync, all inside a fresh DI scope so a failure here cannot
    /// leave a poisoned change tracker for the next source row (see this
    /// class's doc comment for why a fresh scope, not a fresh transaction, is
    /// the right isolation unit here).
    /// </summary>
    private async Task<int> BackfillOneDefinitionAsync(SourceEntity source, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var definitions = scope.ServiceProvider.GetRequiredService<IFieldDefinitionRepository>();
        var versions = scope.ServiceProvider.GetRequiredService<IFieldVersionRepository>();
        var options = scope.ServiceProvider.GetRequiredService<IFieldOptionRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<ICustomFieldsUnitOfWork>();

        var bundle = _bundleBuilder.Build(source);
        await definitions.AddAsync(bundle.Definition, ct);
        await versions.AddAsync(bundle.Version, ct);
        foreach (var option in bundle.Options)
        {
            await options.AddAsync(option, ct);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return bundle.Options.Count;
    }
}
