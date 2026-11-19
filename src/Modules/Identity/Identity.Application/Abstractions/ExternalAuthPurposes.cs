namespace Identity.Application.Abstractions;

/// <summary>
/// Well-known <see cref="ExternalAuthStateTicket.Purpose"/> values.
/// </summary>
public static class ExternalAuthPurposes
{
    /// <summary>Normal federated sign-in.</summary>
    public const string Login = "login";

    /// <summary>
    /// Sudo-gated account linking: the external identity is attached to the admin recorded
    /// in the server-side ticket (never to an admin chosen by the callback request).
    /// </summary>
    public const string Link = "link";

    /// <summary>Returns <c>true</c> when the value is a supported purpose.</summary>
    public static bool IsValid(string? purpose) =>
        string.Equals(purpose, Login, StringComparison.Ordinal)
        || string.Equals(purpose, Link, StringComparison.Ordinal);
}
