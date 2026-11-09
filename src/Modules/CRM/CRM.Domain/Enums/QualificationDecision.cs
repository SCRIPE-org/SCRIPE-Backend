namespace CRM.Domain.Enums;

/// <summary>
/// Explicit decision outcome when qualifying or disqualifying a lead.
/// </summary>
public enum QualificationDecision
{
    /// <summary>Lead verified as legitimate commercial opportunity.</summary>
    Qualified = 1,

    /// <summary>Lead rejected or disqualified with documented reason.</summary>
    Disqualified = 2,
}
