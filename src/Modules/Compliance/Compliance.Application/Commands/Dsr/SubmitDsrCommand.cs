using Compliance.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Dsr;

public record SubmitDsrCommand(
    Guid TenantId,
    SubjectType SubjectType,
    Guid SubjectId,
    string SubjectEmail,
    DsrRequestType RequestType,
    string RegulationCode,
    string? RequesterNotes
) : IRequest<Result<string>>;  // Returns encrypted DSR ID
