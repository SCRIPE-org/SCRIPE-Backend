namespace Compliance.Application.Commands.Dsr;

public record CancelDsrCommand(Guid DsrId, Guid CancelledByAdminId, string? Reason) : IRequest<Result>;
