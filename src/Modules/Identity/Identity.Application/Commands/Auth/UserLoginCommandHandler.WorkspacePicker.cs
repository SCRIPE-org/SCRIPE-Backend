using Core.Application.Common;
using Identity.Application.DTOs.Auth;
using Microsoft.Extensions.Logging;
using DomainUser = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Workspace-picker response builder for <see cref="UserLoginCommandHandler"/>.
/// </summary>
public sealed partial class UserLoginCommandHandler
{
    private async Task<Result<TokenResponse>> BuildWorkspacePickerResponseAsync(
        UserLoginCommand request,
        List<(
            DomainUser User,
            bool PwdVerified,
            bool IsLocked,
            DateTime? LockedUntil
        )> workspaceResults,
        List<DomainUser> passwordVerifiedUsers,
        CancellationToken ct
    )
    {
        var workspaces = workspaceResults
            .Select(r => ToWorkspaceChoiceDto(r.User, r.PwdVerified, r.IsLocked, r.LockedUntil))
            .ToList();

        try
        {
            await _auditService.LogLoginAttemptAsync(
                request.Identifier,
                false,
                false,
                $"Hybrid workspace picker — {workspaceResults.Count} total, {passwordVerifiedUsers.Count} password-verified",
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
