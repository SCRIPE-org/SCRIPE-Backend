using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for <see cref="UpdateFieldVisibilityRuleCommand"/> — Wave 5 row 5.3.
///
/// Runs the SAME validator as the create path. That is the load-bearing part of this handler: Tier 1's
/// ruling R6 records that a guard on only one mutation path is bypassable by ordering the edits, and
/// every guard here describes a configuration that must never exist regardless of how it was reached.
/// </summary>
public sealed class UpdateFieldVisibilityRuleCommandHandler
    : IRequestHandler<UpdateFieldVisibilityRuleCommand, Result>
{
    private readonly IFieldVisibilityRuleRepository _rules;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly ICustomFieldRepository _definitions;
    private readonly IFieldVisibilityRuleValidator _validator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IFieldDefinitionRepository? _fieldDefinitions;

    public UpdateFieldVisibilityRuleCommandHandler(
        IFieldVisibilityRuleRepository rules,
        IFieldVersionRepository fieldVersions,
        ICustomFieldRepository definitions,
        IFieldVisibilityRuleValidator validator,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IFieldDefinitionRepository? fieldDefinitions = null
    )
    {
        _rules = rules;
        _fieldVersions = fieldVersions;
        _definitions = definitions;
        _validator = validator;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _fieldDefinitions = fieldDefinitions;
    }

    public async Task<Result> Handle(UpdateFieldVisibilityRuleCommand request, CancellationToken ct)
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

        // Ownership guard, same shape and same NotFound-not-Forbidden reasoning as every other mutation
        // in this module: a tenant principal must not edit a platform-owned rule or another tenant's,
        // and the response must not leak that the row exists. A null TenantId means "no tenant claim",
        // not "trusted" -- it is reachable by an ordinary global role that was never granted
        // SUPER_ADMIN/SYSTEM_SUPER_ADMIN (see GetFieldHistoryQueryHandler's identical fallback), so
        // that caller must clear the same IsSuperAdmin bar every other platform-row path in this
        // module requires instead of skipping the check entirely.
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

        // The rule's TARGET is resolved from the row, never taken from the request -- retargeting is
        // deliberately not an update (see the command's doc comment). Resolved via the version, which is
        // the only link the row has to a definition.
        var target = await ResolveTargetAsync(rule.FieldVersionId, ct);
        if (target is null)
        {
            // The version or its definition is gone. Rules outlive their field for the soft-delete
            // retention window, so this is reachable -- and it must not be treated as "no constraints
            // apply". Refused, because a rule whose target cannot be identified cannot be validated.
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["customFields.visibilityRules.targetUnresolvable"]
            );
        }

        // Draft lock, same guard and same reason as the create path: editing this rule's expression
        // still lands on `rule`, which hangs off the current Published version, never off an open
        // draft, so the edit would be silently discarded the moment that draft published. Requires
        // both statuses present -- see UpdateCustomFieldCommandHandler's identical guard for why a
        // Draft alone, with no Published version, is not a risk this needs to block.
        var versionsForLock = await _fieldVersions.GetByDefinitionIdsAsync([target.Id], ct);
        if (
            versionsForLock.Any(v => v.Status == CustomFields.Domain.Enums.FieldVersionStatus.Draft)
            && versionsForLock.Any(v =>
                v.Status == CustomFields.Domain.Enums.FieldVersionStatus.Published
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["customFields.versions.editBlockedByOpenDraft"]
            );
        }

        var error = await _validator.ValidateAsync(
            rule.RuleType,
            target,
            request.ExpressionJson,
            excludeRuleId: rule.Id,
            ct
        );
        if (error is not null)
        {
            return error;
        }

        rule.ExpressionJson = request.ExpressionJson;
        rule.Priority = request.Priority;
        rule.ConcurrencyStamp = Guid.NewGuid();

        if (_fieldDefinitions is not null)
        {
            var twin = await _fieldDefinitions.GetByIdAsync(target.Id, ct);
            if (
                twin is not null
                && (
                    (_currentUser.TenantId.HasValue && twin.TenantId == _currentUser.TenantId)
                    || (
                        !_currentUser.TenantId.HasValue
                        && twin.TenantId is null
                        && (
                            _currentUser.IsSystemProtectedAdmin
                            || (_currentUser.IsSuperAdmin && _currentUser.ClaimTenantId is null)
                        )
                    )
                )
            )
            {
                _fieldDefinitions.AdvanceConcurrencyStamp(twin);
            }
        }

        _rules.Update(rule);
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (_unitOfWork.IsConcurrencyConflict(ex))
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                "The field definition was modified concurrently; retry your request."
            );
        }

        return Result.Success();
    }

    /// <summary>
    /// Resolves the definition a rule governs, from the version the rule is stored against.
    ///
    /// Two hops, and the second one relies on a CONVENTION rather than a foreign key:
    /// <c>FieldVersion.FieldDefinitionId</c> equals the source <c>CustomField.Id</c> verbatim (ruling
    /// D2), so no join is needed -- but nothing in the schema enforces it, which is why it is stated
    /// here instead of assumed. Both lookups go through the filtered repository helpers, so a rule on
    /// another tenant's version resolves to null rather than leaking its target.
    /// </summary>
    private async Task<CustomFields.Domain.Entities.CustomField?> ResolveTargetAsync(
        Guid fieldVersionId,
        CancellationToken ct
    )
    {
        var version = await _fieldVersions.GetByIdAsync(fieldVersionId, ct);
        return version is null
            ? null
            : await _definitions.GetByIdAsync(version.FieldDefinitionId, ct);
    }
}
