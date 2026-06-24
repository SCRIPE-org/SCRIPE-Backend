namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Command to cancel dsr.
/// </summary>
public sealed record CancelDsrCommand(Guid DsrId, Guid CancelledByAdminId, string? Reason) : ICommand;
