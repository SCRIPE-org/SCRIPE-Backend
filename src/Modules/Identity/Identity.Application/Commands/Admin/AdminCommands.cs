using Core.Application.Abstractions;
using Core.Application.Messaging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Update admin command
/// </summary>
public sealed record UpdateAdminCommand(
    string Id,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Email,
    string? Notes,
    bool? IsActive
) : ICommand;

/// <summary>
/// Delete admin command (soft delete)
/// </summary>
public sealed record DeleteAdminCommand(string Id) : ICommand;

/// <summary>
/// Activate/deactivate admin command
/// </summary>
public sealed record SetAdminActiveCommand(string Id, bool IsActive) : ICommand;

/// <summary>
/// Change admin password command
/// </summary>
public sealed record ChangeAdminPasswordCommand(
    string AdminId,
    string CurrentPassword,
    string NewPassword,
    string? TwoFactorCode = null
) : ICommand;

/// <summary>
/// Reset admin password (by super admin)
/// </summary>
public sealed record ResetAdminPasswordCommand(string AdminId, string NewPassword)
    : ICommand,
        IRequireFeature
{
    public string RequiredFeatureName => "Identity.Admins.ResetPassword.Enabled";
}
