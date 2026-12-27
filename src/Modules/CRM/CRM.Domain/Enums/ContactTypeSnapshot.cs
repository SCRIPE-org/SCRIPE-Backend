namespace CRM.Domain.Enums;

/// <summary>
/// Contact type snapshot for CRM Account contact references (D1=B).
/// Organization = 0, Person = 1.
/// </summary>
public enum ContactTypeSnapshot
{
    /// <summary>Corporate, club, or enterprise organization entity in Contacts.</summary>
    Organization = 0,

    /// <summary>Individual person entity in Contacts.</summary>
    Person = 1,
}
