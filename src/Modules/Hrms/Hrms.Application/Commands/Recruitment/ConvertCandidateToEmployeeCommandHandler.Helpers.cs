using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Services;
using Hrms.Domain.Entities;

namespace Hrms.Application.Commands.Recruitment;

public sealed partial class ConvertCandidateToEmployeeCommandHandler
{
    private async Task<
        Result<(string? EffectiveBranchId, Guid? EffectiveBranchGuid)>
    > ValidateAndResolveTargetBranchAsync(
        string? requestedHomeBranchId,
        Candidate candidate,
        CancellationToken ct
    )
    {
        var effectiveBranchId = string.IsNullOrWhiteSpace(requestedHomeBranchId)
            ? null
            : requestedHomeBranchId;
        var effectiveBranchGuid = effectiveBranchId is null ? candidate.IntendedBranchId : null;

        if (!string.IsNullOrWhiteSpace(effectiveBranchId))
        {
            var decryptedTargetBranch = _idEncryption.TryDecrypt(effectiveBranchId);
            if (decryptedTargetBranch is { } targetBranch && targetBranch != Guid.Empty)
            {
                if (
                    !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                        _scopeResolver,
                        _currentUser,
                        targetBranch,
                        ct,
                        candidate.TenantId
                    )
                )
                {
                    return Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "Operational branch scope denies converting a candidate into the target branch."
                    );
                }
            }
            else if (
                !await HrmsBranchScopeHelper.HasTenantWideScopeAsync(
                    _scopeResolver,
                    _currentUser,
                    ct,
                    candidate.TenantId
                )
            )
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Operational branch scope denies converting a candidate into the target branch."
                );
            }
        }
        else if (
            !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                _scopeResolver,
                _currentUser,
                effectiveBranchGuid,
                ct,
                candidate.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Operational branch scope denies converting a candidate into the target branch."
            );
        }

        return (effectiveBranchId, effectiveBranchGuid);
    }

    private static bool IsUniqueConstraintViolation(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            var sqlState = current.GetType().GetProperty("SqlState")?.GetValue(current)?.ToString();
            if (sqlState is "23505" or "2601" or "2627")
            {
                return true;
            }

            var message = current.Message;
            if (
                !string.IsNullOrEmpty(message)
                && (
                    message.Contains("duplicate key", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("unique constraint", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("ORA-00001", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                return true;
            }
        }

        return false;
    }
}
