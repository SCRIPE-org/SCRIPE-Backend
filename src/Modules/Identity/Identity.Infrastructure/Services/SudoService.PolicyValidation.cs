using Identity.Application.DTOs.Auth;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Cached elevation factor re-validation against current mandatory factor policies for <see cref="SudoService"/>.
/// </summary>
public sealed partial class SudoService
{
    private async Task<SudoValidationOutcome?> ValidateCachedMethodAgainstCurrentPolicyAsync(
        Guid adminId,
        string sessionHash,
        string ticketJti,
        string cachedMethodUsed,
        CancellationToken ct
    )
    {
        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (IsAdminUnavailableForSudo(admin))
        {
            await _distributedCache.RemoveAsync(BuildSessionKey(adminId, sessionHash), ct);
            await _distributedCache.RemoveAsync(BuildTicketKey(ticketJti), ct);
            return InvalidSudoOutcome(
                "Identity.SudoRevokedOrExpired",
                L(
                    "sudo.ticketAccountUnavailable",
                    "Sudo ticket is no longer active because the administrator account is unavailable."
                )
            );
        }

        var policyEval = await EvaluateFactorPolicyAsync(admin!, ct);
        if (!policyEval.AvailableMethods.Contains(cachedMethodUsed, StringComparer.Ordinal))
        {
            await _distributedCache.RemoveAsync(BuildSessionKey(adminId, sessionHash), ct);
            await _distributedCache.RemoveAsync(BuildTicketKey(ticketJti), ct);
            await _auditService.LogSecurityEventAsync(
                "SudoPolicyDowngradeRefused",
                $"AdminId={adminId}; CachedMethod={cachedMethodUsed}; Policy={policyEval.MandatoryFactorPolicy}",
                ct
            );
            return InvalidSudoOutcome(
                "Identity.SudoPolicyDowngradeRefused",
                L(
                    "sudo.policyDowngradeRefused",
                    "Your elevation factor no longer satisfies your account's mandatory authentication policy. Re-authenticate with your strongest enrolled factor."
                )
            );
        }

        return null;
    }
}
