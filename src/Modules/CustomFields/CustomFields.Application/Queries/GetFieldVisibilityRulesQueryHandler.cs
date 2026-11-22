using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.DTOs;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for <see cref="GetFieldVisibilityRulesQuery"/> — Wave 5 row 5.3's administration read.
///
/// Hand-projected rather than declared as an <c>IObjectMappingRule</c>, unlike FieldGroup's response.
/// The reason is concrete rather than stylistic: two of the fields are DERIVED by parsing
/// <c>ExpressionJson</c>, and a declarative property-to-property mapper cannot express that. Forcing it
/// into one would mean either a mapper that silently drops the derived fields or a second projection
/// layered on top of it.
/// </summary>
public sealed class GetFieldVisibilityRulesQueryHandler
    : IRequestHandler<
        GetFieldVisibilityRulesQuery,
        Result<IReadOnlyList<FieldVisibilityRuleAdminResponse>>
    >
{
    private readonly ICustomFieldRepository _definitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldVisibilityRuleRepository _rules;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetFieldVisibilityRulesQueryHandler(
        ICustomFieldRepository definitions,
        IFieldVersionRepository fieldVersions,
        IFieldVisibilityRuleRepository rules,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _definitions = definitions;
        _fieldVersions = fieldVersions;
        _rules = rules;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<IReadOnlyList<FieldVisibilityRuleAdminResponse>>> Handle(
        GetFieldVisibilityRulesQuery request,
        CancellationToken ct
    )
    {
        var decrypted = _idEncryption.TryDecrypt(request.CustomFieldId);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("customField") }]
            );
        }

        // Existence is checked rather than assumed, so an unknown field is a clean 404 instead of an
        // empty list -- an empty list would be indistinguishable from "this field has no rules", which
        // is exactly the wrong answer to give about a field that does not exist.
        var definition = await _definitions.GetByIdAsync(decrypted.Value, ct);
        if (definition is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        var published = (await _fieldVersions.GetByDefinitionIdsAsync([definition.Id], ct))
            .Where(v => v.Status == FieldVersionStatus.Published)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefault();
        if (published is null)
        {
            // No twin means no rules can exist (ruling R2a refuses creating any), so an empty list is
            // the truthful answer here -- unlike the unknown-field case above.
            return new List<FieldVisibilityRuleAdminResponse>();
        }

        var rules = await _rules.GetByVersionIdAsync(published.Id, ct);

        return rules.Select(ToResponse).ToList();
    }

    private FieldVisibilityRuleAdminResponse ToResponse(
        CustomFields.Domain.Entities.FieldVisibilityRule rule
    )
    {
        // Declared before the condition: `out var` inside a short-circuiting && is not definitely
        // assigned when the left side fails, so the compiler rejects reading it below.
        FieldVisibilityExpression? expression = null;
        var readable =
            rule.RuleType == FieldVisibilityRuleType.Context
            && FieldVisibilityExpression.TryParse(rule.ExpressionJson, out expression, out _);

        return new FieldVisibilityRuleAdminResponse(
            _idEncryption.Encrypt(rule.Id),
            rule.ExpressionJson,
            readable ? expression!.VisibleWhen.FieldKey : null,
            readable
                ? FieldVisibilityExpression.ToWireOperator(expression!.VisibleWhen.Operator)
                : null,
            rule.Priority,
            // A non-Context type counts as unreadable HERE deliberately: it is a row this build will
            // not evaluate as written, and it hides its field at runtime, so an administrator hunting a
            // missing field must see it flagged rather than listed as if it were ordinary.
            !readable
        );
    }
}
