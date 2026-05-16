namespace Compliance.Application.Commands.Dsr;

public record ConfirmErasureCommand(Guid DsrId, Guid AdminId) : IRequest<Result>;
