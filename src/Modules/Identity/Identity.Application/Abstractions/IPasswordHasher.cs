namespace Identity.Application.Abstractions;

/// <summary>
/// Password hashing service.
/// </summary>
public interface IPasswordHasher
{
    /// <summary>
    /// Hash a password.
    /// </summary>
    string Hash(string password);

    /// <summary>
    /// Verify a password against a hash.
    /// </summary>
    bool Verify(string password, string hash);
}
