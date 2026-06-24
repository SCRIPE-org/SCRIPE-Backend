namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Command to confirm erasure.
/// </summary>
public sealed record ConfirmErasureCommand(Guid DsrId, Guid AdminId) : ICommand;
