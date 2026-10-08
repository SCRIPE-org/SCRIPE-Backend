using System.ComponentModel.DataAnnotations;

namespace CustomFields.Application.DTOs;

/// <summary>
/// One visibility rule as the ADMINISTRATION surface sees it â€” Wave 5 row 5.3.
///
/// Distinct from <see cref="FieldVisibilityRuleDescriptor"/>, which is what a data form receives. The
/// two differ on purpose: this one carries the rule's own encrypted id (so it can be edited or deleted)
/// and the raw expression (so it can be round-tripped through an editor without lossy reconstruction),
/// while the descriptor carries only what a client needs to re-evaluate visibility and deliberately
/// exposes no id at all.
/// </summary>
/// <param name="Id">The rule's encrypted id.</param>
/// <param name="ExpressionJson">The stored payload verbatim, for round-tripping through an editor.</param>
/// <param name="OperandFieldKey">Parsed out for display, so a list of rules is readable without the caller
/// having to parse JSON. Null when the stored expression cannot be read.</param>
/// <param name="Operator">Parsed out for display. Null when the expression cannot be read.</param>
/// <param name="Priority">Evaluation order, for determinism and diagnostics only â€” not precedence.</param>
/// <param name="IsUnreadable">
/// True when the stored expression fails to parse. Surfaced rather than hidden because such a rule
/// HIDES its target field at runtime (the evaluator's fail-closed policy), so an administrator looking
/// for "why is this field missing" needs to see it here.
/// </param>
/// <summary>
/// Represents the FieldVisibilityRuleAdminResponse type.
/// </summary>
public sealed record FieldVisibilityRuleAdminResponse(
    string Id,
    string ExpressionJson,
    string? OperandFieldKey,
    string? Operator,
    int Priority,
    bool IsUnreadable
);

/// <summary>Create-rule request body.</summary>
/// <summary>
/// Represents the CreateFieldVisibilityRuleRequest type.
/// </summary>
public sealed record CreateFieldVisibilityRuleRequest(
    [Required] string CustomFieldId,
    // No MaxLength: ExpressionJson is deliberately unbounded text in the schema, matching
    // FieldVersion.ConfigJson. The payload is validated by shape instead -- an over-long body fails the
    // parser rather than a length attribute, and inventing a cap here would put a number in the
    // contract that the database does not enforce.
    [Required] string ExpressionJson,
    int Priority = 0
);

/// <summary>Update-rule request body. The target field is immutable â€” see the command's doc comment.</summary>
/// <summary>
/// Represents the UpdateFieldVisibilityRuleRequest type.
/// </summary>
public sealed record UpdateFieldVisibilityRuleRequest(
    [Required] string ExpressionJson,
    int Priority = 0,
    byte[]? RowVersion = null
);
