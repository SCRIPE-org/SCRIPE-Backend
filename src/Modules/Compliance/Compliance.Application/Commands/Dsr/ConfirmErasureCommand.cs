namespace Compliance.Application.Commands.Dsr;

public sealed record ConfirmErasureCommand(Guid DsrId, Guid AdminId) : ICommand;
