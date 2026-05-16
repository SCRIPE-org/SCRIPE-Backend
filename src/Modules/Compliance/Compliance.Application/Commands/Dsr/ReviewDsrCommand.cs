namespace Compliance.Application.Commands.Dsr;

public record ReviewDsrCommand(
    Guid DsrId,
    bool IsApproved,
    Guid ReviewingAdminId,
    string? Resolution
) : IRequest<Result>;
