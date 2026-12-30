using System.Security.Claims;

namespace Core.Application.Authorization;

/// <summary>Canonical wire identifiers and strict claim parsers for human account families.</summary>
public static class AccountPrincipalTypes
{
    /// <summary>The signed claim identifying the account family.</summary>
    public const string ClaimName = "principal_type";

    /// <summary>An operational user.</summary>
    public const string User = "user";

    /// <summary>A customer account.</summary>
    public const string CustomerAccount = "customer_account";

    /// <summary>Returns true when <paramref name="value"/> is an exact canonical account family.</summary>
    public static bool IsValidFamily(string? value) => value is User or CustomerAccount;

    /// <summary>
    /// Validates that <paramref name="principal"/> carries exactly one <see cref="ClaimName"/>
    /// claim paired consistently with exactly one <c>operational_user</c> flag, rejecting obsolete
    /// principal family strings, pre-cutover <c>user</c> customer tokens, and customer
    /// impersonation claims.
    /// </summary>
    public static bool TryReadSessionPrincipal(ClaimsPrincipal? principal, out bool isOperationalUser)
    {
        isOperationalUser = false;
        if (
            principal is null
            || principal.FindAll(ClaimName).ToArray() is not [var family]
            || principal.FindAll("operational_user").ToArray() is not [var flag]
        )
        {
            return false;
        }

        isOperationalUser = family.Value == User;
        return isOperationalUser
            ? flag.Value == "true"
            : family.Value == CustomerAccount
                && flag.Value == "false"
                && !principal.HasClaim(c => c.Type == "imp");
    }

    /// <summary>
    /// Defense-in-depth gate for operational authorization policies: requires either an
    /// unambiguous operational user principal (<c>principal_type="user"</c> + <c>operational_user="true"</c>)
    /// or a machine API-key principal (<c>auth_method="api_key"</c> + <c>operational_user="true"</c> with no
    /// <c>principal_type</c> claim).
    /// </summary>
    public static bool HasOperationalUserOrApiKeyClaim(ClaimsPrincipal? principal)
    {
        if (principal is null)
            return false;

        if (principal.FindAll("operational_user").ToArray() is not [{ Value: "true" }])
            return false;

        var familyClaims = principal.FindAll(ClaimName).ToArray();
        if (familyClaims is [{ Value: User }])
            return true;

        return familyClaims.Length == 0
            && principal.FindAll("auth_method").ToArray() is [{ Value: "api_key" }];
    }
}
