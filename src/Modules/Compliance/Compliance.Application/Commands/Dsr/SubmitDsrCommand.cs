using Compliance.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Command to submit dsr.
/// </summary>
public sealed record SubmitDsrCommand(
    Guid TenantId,
    SubjectType SubjectType,
    Guid SubjectId,
    string SubjectEmail,
    DsrRequestType RequestType,
    string RegulationCode,
    string? RequesterNotes
) : ICommand<string>;  // Returns encrypted DSR ID
