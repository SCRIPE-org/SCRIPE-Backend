namespace Compliance.Application.Commands.Dsr;

public sealed record ReviewDsrCommand(
    Guid DsrId,
    bool IsApproved,
    Guid ReviewingAdminId,
    string? Resolution
) : ICommand;
