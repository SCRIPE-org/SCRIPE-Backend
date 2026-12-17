using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

using Entity = CustomFields.Domain.Entities.FieldVisibilityRule;

/// <summary>
/// Handler for <see cref="CreateFieldVisibilityRuleCommand"/> — <c>FieldVisibilityRule</c>'s first
/// write path (Wave 5 row 5.3).
///
/// Every semantic guard lives in <see cref="IFieldVisibilityRuleValidator"/>, shared with the update
/// path, because Tier 1's ruling R6 already demonstrated that a guard present on only one mutation path
/// is bypassable by ordering the edits. What stays here is the part that is genuinely create-only:
/// resolving the target field's Published version to attach the row to.
/// </summary>
public sealed class CreateFieldVisibilityRuleCommandHandler
    : IRequestHandler<CreateFieldVisibilityRuleCommand, Result<string>>
{
    private readonly ICustomFieldRepository _definitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldVisibilityRuleRepository _rules;
    private readonly IFieldVisibilityRuleValidator _validator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IFieldDefinitionRepository? _fieldDefinitions;

    public CreateFieldVisibilityRuleCommandHandler(
        ICustomFieldRepository definitions,
        IFieldVersionRepository fieldVersions,
        IFieldVisibilityRuleRepository rules,
        IFieldVisibilityRuleValidator validator,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IFieldDefinitionRepository? fieldDefinitions = null
    )
    {
        _definitions = definitions;
        _fieldVersions = fieldVersions;
        _rules = rules;
        _validator = validator;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _fieldDefinitions = fieldDefinitions;
    }

    public async Task<Result<string>> Handle(
        CreateFieldVisibilityRuleCommand request,
        CancellationToken ct
    )
    {
        var decrypted = _idEncryption.TryDecrypt(request.CustomFieldId);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("fieldVisibilityRule") }]
            );
        }

        var target = await _definitions.GetByIdAsync(decrypted.Value, ct);
        if (target is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        var error = await _validator.ValidateAsync(
            request.RuleType,
            target,
            request.ExpressionJson,
            excludeRuleId: null,
            ct
        );
        if (error is not null)
        {
            return error;
        }

        // ── Ruling R2a: a field with no Published FieldVersion cannot carry rules ────────────────
        //
        // Rules hang off FieldVersion, and only two code paths ever create one: the create-custom-field
        // handler (always, for new fields) and a manual super-admin backfill. NOTHING self-heals a
        // missing twin -- the repair command explicitly counts them as skipped rather than creating
        // them -- so a field predating the versioning tables may genuinely have none.
        //
        // REFUSED rather than tolerated, and that is the whole point. Every consumer treats a missing
        // version as "skip", so a rule stored against nothing would look configured in the admin UI and
        // enforce nothing at all. For a feature whose entire job is hiding, silent non-enforcement is
        // the worst available failure. The message names the backfill so the operator can act.
        var versions = await _fieldVersions.GetByDefinitionIdsAsync([target.Id], ct);
        var published = versions
            .Where(v => v.Status == FieldVersionStatus.Published)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefault();
        if (published is null)
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["customFields.visibilityRules.noPublishedVersion", new { key = target.Key }]
            );
        }

        // Draft lock, same guard and same reason as UpdateCustomFieldCommandHandler's: a rule created
        // here attaches to `published`, never to an open draft, so it would be orphaned the moment that
        // draft published and demoted `published` to Deprecated -- silently, since GetFieldVisibilityRulesQueryHandler
        // reads scoped to the current Published version only. Refused outright rather than left to happen.
        if (versions.Any(v => v.Status == FieldVersionStatus.Draft))
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["customFields.versions.editBlockedByOpenDraft"]
            );
        }

        var rule = new Entity
        {
            Id = Guid.NewGuid(),
            // EffectiveTenantId, matching the tenant the definition lookup above was authorized under.
            // Deliberately NOT copying target.TenantId: a platform-global field is visible to every
            // tenant, and a tenant adding a rule to one must not thereby write a rule that applies to
            // everybody else's records.
            TenantId = _currentUser.EffectiveTenantId,
            FieldVersionId = published.Id,
            RuleType = FieldVisibilityRuleType.Context,
            ExpressionJson = request.ExpressionJson,
            Priority = request.Priority,
            ConcurrencyStamp = Guid.NewGuid(),
        };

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

        await _rules.AddAsync(rule, ct);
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

        return _idEncryption.Encrypt(rule.Id);
    }
}
