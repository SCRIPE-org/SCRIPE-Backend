using Core.Application.Common;
using Identity.Application.DTOs.Auth;
using Microsoft.Extensions.Logging;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Workspace-picker response builder for <see cref="AdminLoginCommandHandler"/>.
/// </summary>
public sealed partial class AdminLoginCommandHandler
{
    private async Task<Result<TokenResponse>> BuildWorkspacePickerResponseAsync(
        AdminLoginCommand request,
        List<(
            AdminEntity Admin,
            bool PwdVerified,
            bool IsLocked,
            DateTime? LockedUntil
        )> workspaceResults,
        List<AdminEntity> passwordVerifiedAdmins,
        CancellationToken ct
    )
    {
        var workspaces = workspaceResults
            .Select(r => ToWorkspaceChoiceDto(r.Admin, r.PwdVerified, r.IsLocked, r.LockedUntil))
            .ToList();

        try
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                false,
                $"Hybrid workspace picker — {workspaceResults.Count} total, {passwordVerifiedAdmins.Count} password-verified",
                ct
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to log hybrid workspace picker login audit event");
        }

        return new TokenResponse(
            AccessToken: null!,
            RefreshToken: null!,
            ExpiresAt: DateTime.MinValue,
            RequiresWorkspaceSelection: true,
            AvailableWorkspaces: workspaces
        );
    }
}
