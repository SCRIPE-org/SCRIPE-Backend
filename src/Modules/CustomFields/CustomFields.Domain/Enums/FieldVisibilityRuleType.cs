namespace CustomFields.Domain.Enums;

/// <summary>
/// Discriminates what a FieldVisibilityRule's ExpressionJson actually
/// expresses. Minimal 3-value set for this wave's landing schema -- the real
/// rule DSL (what ExpressionJson's shape is per RuleType, how rules combine
/// when a field has more than one, how Priority breaks ties) is Wave 5
/// admin-surface design work, not yet specified. This wave only creates the
/// table and this enum so the shape exists for that later design to fill in.
/// </summary>
public enum FieldVisibilityRuleType
{
    Permission = 0,
    Role = 1,
    Context = 2,
}
