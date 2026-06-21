namespace Compliance.Application.Commands.Dsr;

public sealed record CancelDsrCommand(Guid DsrId, Guid CancelledByAdminId, string? Reason) : ICommand;
