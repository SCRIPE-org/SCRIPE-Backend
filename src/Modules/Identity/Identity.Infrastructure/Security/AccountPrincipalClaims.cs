using System.Security.Claims;

namespace Identity.Infrastructure.Security;

/// <summary>
/// Validates account access tokens only. The admin flag still feeds authorization checks,
/// but it cannot identify an account on its own or override the signed account family.
/// </summary>
internal static class AccountPrincipalClaims
{
    internal const string ClaimName = "principal_type";
    internal const string Admin = "admin";
    internal const string CustomerAccount = "customer_account";

    internal static bool TryRead(ClaimsPrincipal? principal, out bool isAdmin)
    {
        isAdmin = false;
        if (
            principal is null
            || principal.FindAll(ClaimName).ToArray() is not [var family]
            || principal.FindAll("admin").ToArray() is not [var flag]
        )
        {
            return false;
        }

        isAdmin = family.Value == Admin;
        return isAdmin
            ? flag.Value == "true"
            : family.Value == CustomerAccount
                && flag.Value == "false"
                && !principal.HasClaim(c => c.Type == "imp");
    }
}
