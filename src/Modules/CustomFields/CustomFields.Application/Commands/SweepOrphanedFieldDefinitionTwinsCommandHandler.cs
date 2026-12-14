using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for SweepOrphanedFieldDefinitionTwinsCommand. See the command's
/// own doc comment for the full D28 ruling. Single SaveChangesAsync, no
/// batching -- the real-world orphan count (pre-Step-1.4 deletes only) is
/// expected to be small, unlike RepairFieldDefinitionTwinsCommandHandler
/// which can touch every field in the system.
/// </summary>
public sealed class SweepOrphanedFieldDefinitionTwinsCommandHandler
    : IRequestHandler<SweepOrphanedFieldDefinitionTwinsCommand, Result<OrphanSweepResult>>
{
    private readonly ICustomFieldRepository _customFields;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    public SweepOrphanedFieldDefinitionTwinsCommandHandler(
        ICustomFieldRepository customFields,
        IFieldDefinitionRepository fieldDefinitions,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _customFields = customFields;
        _fieldDefinitions = fieldDefinitions;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result<OrphanSweepResult>> Handle(
        SweepOrphanedFieldDefinitionTwinsCommand request,
        CancellationToken ct
    )
    {
        // Defense in depth: the endpoint is [PermissionRequired] + [AdminOnly],
        // but a dangerous one-shot data operation re-checks server-side
        // authority in the handler too -- same idiom every prior ops command
        // in this module uses.
        if (
            !(
                _currentUser.IsSystemProtectedAdmin
                || (_currentUser.IsSuperAdmin && _currentUser.ClaimTenantId is null)
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["customFields.backfill.forbiddenNotSuperAdmin"]
            );
        }

        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.PlatformCrossTenant,
            "CustomFields.SweepOrphanedFieldDefinitionTwins"
        );

        var deletedSourceIds = (
            await _customFields.GetAllDeletedIdsIgnoringTenantAsync(ct)
        ).ToHashSet();
        if (deletedSourceIds.Count == 0)
        {
            return new OrphanSweepResult(0, Array.Empty<Guid>());
        }

        // FieldDefinition.Id == CustomField.Id (reused verbatim, D2) -- a
        // direct id-set lookup, no join. GetByIdsIgnoringTenantAsync already
        // excludes already-deleted twins, so every row returned here
        // genuinely still needs sweeping.
        var twins = await _fieldDefinitions.GetByIdsIgnoringTenantAsync(deletedSourceIds, ct);

        foreach (var twin in twins)
        {
            // Same Repository.Delete -> ISoftDeletable conversion
            // DeleteCustomFieldCommandHandler already relies on
            // (BaseDbContext.HandleAuditableEntities turns the Deleted state
            // into Modified + IsDeleted=true) -- never a physical row removal.
            _fieldDefinitions.Delete(twin);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return new OrphanSweepResult(twins.Count, twins.Select(t => t.Id).ToList());
    }
}
