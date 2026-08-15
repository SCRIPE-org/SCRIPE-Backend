using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CustomFields.Domain.Enums;

namespace CustomFields.Domain.Entities;

/// <summary>
/// Role/permission/context-based visibility rule for one FieldVersion's
/// rendering (SCRIPE_Ultimate_Master_Blueprint.md Appendix A.12's
/// FieldVisibilityRule contract: "Rule type, expression contract,
/// priority"). This wave (design spec §8, Step 1.1 Expand) creates this
/// table only -- the real rule DSL (what ExpressionJson contains per
/// RuleType, how multiple rules on one FieldVersion combine, what Priority
/// breaks ties on) is Wave 5 admin-surface design work not yet specified.
/// Nothing reads or writes this table in this wave; every field is
/// unconditionally visible until a later wave's visibility-rule evaluator
/// exists.
/// </summary>
public class FieldVisibilityRule : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Denormalized from the parent FieldVersion, same reasoning as FieldVersion.TenantId.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Same module and DbContext, so a real FK is legal here.</summary>
    public Guid FieldVersionId { get; set; }
    public FieldVersion FieldVersionNavigation { get; set; } = null!;

    public FieldVisibilityRuleType RuleType { get; set; }

    /// <summary>The rule payload. Shape is per-RuleType and not yet defined -- see the class doc comment. Unbounded text, same reasoning as FieldVersion.ConfigJson.</summary>
    public string ExpressionJson { get; set; } = null!;

    /// <summary>Evaluation order when a FieldVersion has more than one rule. Combination semantics not yet defined (Wave 5).</summary>
    public int Priority { get; set; }

    /// <summary>App-managed optimistic concurrency token -- see this plan's Global Constraints for why this is a Guid, not a byte[] RowVersion.</summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}
