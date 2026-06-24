namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Command to review dsr.
/// </summary>
public sealed record ReviewDsrCommand(
    Guid DsrId,
    bool IsApproved,
    Guid ReviewingAdminId,
    string? Resolution
) : ICommand;
