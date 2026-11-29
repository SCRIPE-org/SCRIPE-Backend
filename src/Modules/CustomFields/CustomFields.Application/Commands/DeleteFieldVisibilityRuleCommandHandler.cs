using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for <see cref="DeleteFieldVisibilityRuleCommand"/> — Wave 5 row 5.3.
///
/// Soft delete, and it needs no cascade of its own. A rule owns nothing: deleting the last rule on a
/// field simply makes that field unconditionally visible again, which is the correct meaning of "no
/// rules". Contrast <c>DeleteFieldGroupCommandHandler</c>, which has to ungroup every definition
/// pointing at the group it deletes.
///
/// Deleting a rule can only ever REVEAL a field, never hide one, and revealing cannot destroy data --
/// stored values are preserved while hidden (decision PD-7), so a field that comes back shows whatever
/// it always held.
/// </summary>
public sealed class DeleteFieldVisibilityRuleCommandHandler
    : IRequestHandler<DeleteFieldVisibilityRuleCommand, Result>
{
    private readonly IFieldVisibilityRuleRepository _rules;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public DeleteFieldVisibilityRuleCommandHandler(
        IFieldVisibilityRuleRepository rules,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _rules = rules;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteFieldVisibilityRuleCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("fieldVisibilityRule") }]
            );
        }

        var rule = await _rules.GetByIdAsync(decrypted.Value, ct);
        if (rule is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldVisibilityRule"));
        }

        // Same ownership guard as the update path (see UpdateFieldVisibilityRuleCommandHandler): a
        // null TenantId means "no tenant claim", not "trusted" -- an ordinary global role without
        // SUPER_ADMIN/SYSTEM_SUPER_ADMIN must still clear IsSuperAdmin before touching a rule it
        // doesn't own, exactly like every other platform-row path in this module.
        if (_currentUser.TenantId.HasValue)
        {
            if (rule.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldVisibilityRule"));
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldVisibilityRule"));
        }

        // Soft delete via the audit flags, not Remove(): the module has no global soft-delete query
        // filter (Oracle limitation), so every read filters IsDeleted explicitly and this is what those
        // filters key on. A hard Remove would also defeat the retention sweep that eventually reclaims
        // the row.
        rule.IsDeleted = true;
        rule.DeletedAt = DateTime.UtcNow;
        rule.DeletedBy = _currentUser.Id;
        rule.ConcurrencyStamp = Guid.NewGuid();

        _rules.Update(rule);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
