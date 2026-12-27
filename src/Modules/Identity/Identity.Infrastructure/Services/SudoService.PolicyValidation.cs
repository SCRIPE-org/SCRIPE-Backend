using Identity.Application.DTOs.Auth;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Cached elevation factor re-validation against current mandatory factor policies for <see cref="SudoService"/>.
/// </summary>
public sealed partial class SudoService
{
    private async Task<SudoValidationOutcome?> ValidateCachedMethodAgainstCurrentPolicyAsync(
        Guid userId,
        string sessionHash,
        string ticketJti,
        string cachedMethodUsed,
        CancellationToken ct
    )
    {
        var user = await _userRepository.GetWithRolesAsync(userId, ct);
        if (IsOperationalUserUnavailableForSudo(user))
        {
            await _distributedCache.RemoveAsync(BuildSessionKey(userId, sessionHash), ct);
            await _distributedCache.RemoveAsync(BuildTicketKey(ticketJti), ct);
            return InvalidSudoOutcome(
                "Identity.SudoRevokedOrExpired",
                L(
                    "sudo.ticketAccountUnavailable",
                    "Sudo ticket is no longer active because the operator account is unavailable."
                )
            );
        }

        var policyEval = await EvaluateFactorPolicyAsync(user!, ct);
        if (!policyEval.AvailableMethods.Contains(cachedMethodUsed, StringComparer.Ordinal))
        {
            await _distributedCache.RemoveAsync(BuildSessionKey(userId, sessionHash), ct);
            await _distributedCache.RemoveAsync(BuildTicketKey(ticketJti), ct);
            await _auditService.LogSecurityEventAsync(
                "SudoPolicyDowngradeRefused",
                $"UserId={userId}; CachedMethod={cachedMethodUsed}; Policy={policyEval.MandatoryFactorPolicy}",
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
