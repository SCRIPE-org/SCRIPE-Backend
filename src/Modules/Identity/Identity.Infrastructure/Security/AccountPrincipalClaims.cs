using System.Security.Claims;
using Core.Application.Authorization;

namespace Identity.Infrastructure.Security;

/// <summary>
/// Validates account access tokens only. The admin flag still feeds authorization checks,
/// but it cannot identify an account on its own or override the signed account family.
/// </summary>
internal static class AccountPrincipalClaims
{
    internal static bool TryRead(ClaimsPrincipal? principal, out bool isAdmin) =>
        AccountPrincipalTypes.TryReadSessionPrincipal(principal, out isAdmin);
}
