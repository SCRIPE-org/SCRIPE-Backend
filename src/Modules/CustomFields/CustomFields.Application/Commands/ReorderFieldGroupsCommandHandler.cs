using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for <see cref="ReorderFieldGroupsCommand"/> -- "four things to get right" #3
/// (reorder must be idempotent and safe).
///
/// Shape: a full reordered-array POST, the same house pattern
/// Identity.Application.Commands.Menu.ReorderMenuItemsCommandHandler uses for menu
/// items (as opposed to per-move relative deltas, or OptionsEditorDialog's frontend-only
/// full-array-per-move pattern flagged as unbatched by the Wave 5 pre-plan analysis).
///
/// Safety: every item is decrypted, bulk-resolved, and ownership-checked in a FIRST pass,
/// before any row is mutated. A single invalid/inaccessible item, a duplicate id, or a
/// payload mixing more than one EntityTypeKey fails the whole request with nothing
/// persisted, rather than leaving a partially-applied or nonsense order.
///
/// Idempotency: SortOrder is assigned directly from the payload (not incremented/moved
/// relative to current state), so re-submitting the exact same payload after a partial
/// client-side retry converges to the identical final state every time.
///
/// Bulk resolve, not a per-item GetByIdAsync loop -- fix round 1 (M-1): this module's own
/// IFieldDefinitionRepository.GetByIdsIgnoringTenantAsync doc comment explicitly prefers a
/// bulk load over a per-row round trip, and IReadRepository.FindAsync (already on
/// IFieldGroupRepository, no new method needed) is a clean swap. The tenant global query
/// filter still applies -- FindAsync does not call IgnoreQueryFilters, so another tenant's
/// private group is excluded from the result exactly as a per-item GetByIdAsync would have
/// excluded it.
/// </summary>
public sealed class ReorderFieldGroupsCommandHandler
    : IRequestHandler<ReorderFieldGroupsCommand, Result>
{
    // Fix round 1 (M-1): same batch-cap idiom as
    // GetBulkEntityCustomFieldValuesQueryHandler.MaxOwnerIds.
    private const int MaxReorderItems = 100;

    private readonly IFieldGroupRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public ReorderFieldGroupsCommandHandler(
        IFieldGroupRepository repository,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(ReorderFieldGroupsCommand request, CancellationToken ct)
    {
        if (request.Items.Count > MaxReorderItems)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["customFields.groups.tooManyReorderItems", new { max = MaxReorderItems }]
            );
        }

        // Decrypt every id up front (cheap, no DB round trip) before any existence check.
        var decryptedIds = new List<Guid>(request.Items.Count);
        foreach (var item in request.Items)
        {
            var decrypted = _idEncryption.TryDecrypt(item.Id);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("fieldGroup") }]
                );
            }

            decryptedIds.Add(decrypted.Value);
        }

        // Fix round 1 (M-9): reject a payload that reuses the same group id twice -- silently
        // accepting one would let the LAST occurrence win with no signal to the caller that an
        // earlier SortOrder in their own payload was discarded.
        if (decryptedIds.Distinct().Count() != decryptedIds.Count)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["customFields.groups.duplicateIdInReorder"]
            );
        }

        var entitiesById = (
            await _repository.FindAsync(g => decryptedIds.Contains(g.Id), ct)
        ).ToDictionary(g => g.Id);

        var resolved = new List<(FieldGroup Entity, int SortOrder)>(request.Items.Count);
        for (var i = 0; i < request.Items.Count; i++)
        {
            if (!entitiesById.TryGetValue(decryptedIds[i], out var entity))
            {
                // Missing from the bulk result covers both "does not exist" and "soft-deleted"
                // (FindAsync already filters !IsDeleted) with the same NotFound the old per-item
                // GetByIdAsync loop returned for either case.
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
            }

            // Same ownership guard as Update/Delete -- a tenant principal cannot
            // reorder a platform-owned group or another tenant's group.
            if (_currentUser.TenantId.HasValue)
            {
                if (entity.TenantId != _currentUser.TenantId)
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
                }
            }
            else if (!_currentUser.IsSuperAdmin)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
            }

            resolved.Add((entity, request.Items[i].SortOrder));
        }

        // Fix round 1 (M-9): reject a payload mixing groups from more than one EntityTypeKey.
        // SortOrder only has meaning within one entity type's own group list
        // (GetFieldGroupsQueryHandler filters by EntityTypeKey before ordering), so a
        // cross-entity-type payload would silently produce a nonsense ordering rather than
        // fail loudly.
        if (resolved.Select(r => r.Entity.EntityTypeKey).Distinct().Count() > 1)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["customFields.groups.entityTypeMismatchInReorder"]
            );
        }

        foreach (var (entity, sortOrder) in resolved)
        {
            entity.SortOrder = sortOrder;
            entity.ConcurrencyStamp = Guid.NewGuid();
            _repository.Update(entity);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
