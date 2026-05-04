using Compliance.Domain.Enums;

namespace Compliance.Application.Commands.Dsr;

public record SubmitDsrCommand(
    Guid TenantId,
    SubjectType SubjectType,
    Guid SubjectId,
    string SubjectEmail,
    DsrRequestType RequestType,
    string RegulationCode,
    string? RequesterNotes
) : ICommand<string>;  // Returns encrypted DSR ID
