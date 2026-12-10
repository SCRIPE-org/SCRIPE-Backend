using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Operational branch selection validation helpers for <see cref="UpdateAccountDossierCommandHandler"/>.
/// </summary>
public sealed partial class UpdateAccountDossierCommandHandler
{
    private async Task<Error?> ApplyBranchSelectionAsync(
        Identity.Domain.Entities.Admin admin,
        UpdateAccountDossierCommand request,
        List<string> changes,
        CancellationToken ct
    )
    {
        var hasBranchId = !string.IsNullOrWhiteSpace(request.ActiveBranchId);
        var hasBranchName = !string.IsNullOrWhiteSpace(request.ActiveBranchName);

        if (!hasBranchId && !hasBranchName)
        {
            if (
                (request.ActiveBranchId is not null || request.ActiveBranchName is not null)
                && admin.ActiveBranchName is not null
            )
            {
                changes.Add($"ActiveBranchName: '{admin.ActiveBranchName}' → ''");
                admin.ActiveBranchName = null;
            }
            return null;
        }

        if (!admin.TenantId.HasValue || admin.TenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Platform Sovereign administrators cannot bind to a commercial tenant branch."
            );
        }

        var activeTenantId =
            _currentUser is { IsMembershipContext: true, EffectiveTenantId: { } effTenantId }
            && effTenantId != Guid.Empty
                ? effTenantId
                : admin.TenantId.Value;

        if (_branchReader is null || _scopeAccessResolver is null)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Operational branch validation services are unavailable."
            );
        }

        BranchOperationsSummary? verifiedBranch;
        if (hasBranchId)
        {
            if (_idEncryption is null)
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Operational branch validation services are unavailable."
                );
            }

            var decryptedBranchId = _idEncryption.TryDecrypt(request.ActiveBranchId!.Trim());
            if (!decryptedBranchId.HasValue || decryptedBranchId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Invalid operational branch identifier."
                );
            }

            var branchResult = await _branchReader.GetActiveByIdAsync(
                activeTenantId,
                decryptedBranchId.Value,
                ct
            );
            if (branchResult.IsFailure)
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "The selected operational branch does not belong to your active organization or is inactive."
                );
            }

            verifiedBranch = branchResult.Value;
            if (
                hasBranchName
                && !string.Equals(
                    verifiedBranch.BranchName,
                    request.ActiveBranchName!.Trim(),
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Selected branch name does not match the specified branch identifier."
                );
            }
        }
        else
        {
            var activeBranches = await _branchReader.GetActiveByTenantAsync(activeTenantId, ct);
            var requestedName = request.ActiveBranchName!.Trim();
            var matches = activeBranches
                .Where(b =>
                    string.Equals(b.BranchName, requestedName, StringComparison.OrdinalIgnoreCase)
                )
                .ToArray();
            if (matches.Length != 1)
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "The selected operational branch does not belong to your active organization or is ambiguous."
                );
            }

            verifiedBranch = matches[0];
        }

        var isAuthorized = await _scopeAccessResolver.CanAccessBranchAsync(
            activeTenantId,
            verifiedBranch.BranchId,
            ct: ct
        );
        if (!isAuthorized)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "You do not have operational scope access to the selected branch."
            );
        }

        if (
            !string.Equals(
                admin.ActiveBranchName,
                verifiedBranch.BranchName,
                StringComparison.Ordinal
            )
        )
        {
            changes.Add(
                $"ActiveBranchName: '{admin.ActiveBranchName}' → '{verifiedBranch.BranchName}'"
            );
            admin.ActiveBranchName = verifiedBranch.BranchName;
        }

        return null;
    }
}
