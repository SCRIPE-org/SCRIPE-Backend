using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Commands;

/// <summary>
/// Create a visibility rule on one custom field — Wave 5 row 5.3, <c>FieldVisibilityRule</c>'s first
/// write path.
///
/// THE FIELD IS ADDRESSED, NOT THE VERSION
/// --------------------------------------
/// A rule is STORED against a <c>FieldVersion</c>, but <c>CustomFieldId</c> is what callers have: no
/// endpoint anywhere in this module exposes a version id, and the client only ever sees encrypted
/// definition ids. The handler resolves the field's currently Published version itself.
/// </summary>
public sealed record CreateFieldVisibilityRuleCommand(
    string CustomFieldId,
    string ExpressionJson,
    int Priority,
    /// <summary>
    /// Accepted and then REFUSED for anything but <c>Context</c> (ruling R1), rather than omitted from
    /// the command entirely. Omitting it would leave an administrator who expects role-based hiding
    /// with no way to discover where that lives; refusing it explains that field-level security owns
    /// that question.
    /// </summary>
    FieldVisibilityRuleType RuleType = FieldVisibilityRuleType.Context
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Update a rule's expression or priority. The target field is immutable once created — retargeting a
/// rule is indistinguishable from deleting it and writing a new one, and treating it as an edit would
/// let a single request move a rule onto a field that fails the guards the original target passed.
/// </summary>
public sealed record UpdateFieldVisibilityRuleCommand(
    string Id,
    string ExpressionJson,
    int Priority,
    byte[]? RowVersion = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Delete a rule (soft delete). Deleting the last rule on a field makes it unconditionally visible
/// again, which is the correct meaning of "no rules" and needs no separate action.
/// </summary>
public sealed record DeleteFieldVisibilityRuleCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}
