using Identity.Application.Abstractions;

namespace Identity.Application.Services;

/// <summary>
/// Performs uniform dummy password hashing work on early-exit authentication branches
/// (unknown identifier, inactive/unactivated/locked account, SsoOnly rejection)
/// to mitigate credential timing side-channels.
/// </summary>
public static class ConstantTimePasswordVerificationHelper
{
    /// <summary>
    /// Precomputed syntactically valid <c>$s2$</c> work-factor-12 hash digest used exclusively
    /// for constant-time dummy verification. This value does not correspond to any real account.
    /// </summary>
    public const string DummyPasswordHash =
        "$s2$$2a$12$R9h/cIPz0gi.URNNX3kh2OPST9/PgBkqquzi.Ss7KIUgO2t0jWMUW";

    /// <summary>
    /// Runs full pre-hash + BCrypt work-factor-12 verification against <see cref="DummyPasswordHash"/>.
    /// </summary>
    public static void VerifyDummy(IPasswordHasher passwordHasher, string? candidatePassword)
    {
        ArgumentNullException.ThrowIfNull(passwordHasher);
        _ = passwordHasher.Verify(candidatePassword ?? string.Empty, DummyPasswordHash);
    }
}
