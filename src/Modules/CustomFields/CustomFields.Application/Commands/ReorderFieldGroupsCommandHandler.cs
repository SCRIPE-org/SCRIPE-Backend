using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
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
/// Safety: every item is resolved and ownership-checked in a FIRST pass, before any row
/// is mutated. A single invalid/inaccessible item fails the whole request with nothing
/// persisted, rather than leaving a partially-applied order.
///
/// Idempotency: SortOrder is assigned directly from the payload (not incremented/moved
/// relative to current state), so re-submitting the exact same payload after a partial
/// client-side retry converges to the identical final state every time.
/// </summary>
public sealed class ReorderFieldGroupsCommandHandler : IRequestHandler<ReorderFieldGroupsCommand, Result>
{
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
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(ReorderFieldGroupsCommand request, CancellationToken ct)
    {
        var resolved = new List<(FieldGroup Entity, int SortOrder)>(request.Items.Count);

        foreach (var item in request.Items)
        {
            var decrypted = _idEncryption.TryDecrypt(item.Id);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("fieldGroup") }]);
            }

            var entity = await _repository.GetByIdAsync(decrypted.Value, ct);
            if (entity == null || entity.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
            }

            // Same ownership guard as Update/Delete -- a tenant principal cannot
            // reorder a platform-owned group or another tenant's group.
            if (_currentUser.TenantId.HasValue && entity.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
            }

            resolved.Add((entity, item.SortOrder));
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
