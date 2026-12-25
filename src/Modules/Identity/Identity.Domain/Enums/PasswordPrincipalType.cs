namespace Identity.Domain.Enums;

/// <summary>
/// Discriminates the principal aggregate that owns a recorded <see cref="Entities.PasswordHistory"/> entry.
/// </summary>
public enum PasswordPrincipalType
{
    /// <summary>Workspace or platform administrator (<see cref="Entities.User"/>).</summary>
    User = 0,

    /// <summary>End user / athlete / customer (<see cref="Entities.CustomerAccount"/>).</summary>
    CustomerAccount = 1,
}
