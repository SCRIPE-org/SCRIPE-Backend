namespace CRM.Domain.Enums;

/// <summary>
/// Party type snapshot for CRM Account party references (D1=B).
/// Organization = 0, Person = 1.
/// </summary>
public enum PartyTypeSnapshot
{
    /// <summary>Corporate, club, or enterprise organization entity in PartyKernel.</summary>
    Organization = 0,

    /// <summary>Individual person entity in PartyKernel.</summary>
    Person = 1,
}
