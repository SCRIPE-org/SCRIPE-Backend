using Compliance.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Abstractions;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Command payload record used to execute state changes for submit dsr command.
/// Contains fields such as TenantId, SubjectId, SubjectEmail, RegulationCode.
/// </summary>
public sealed record SubmitDsrCommand(
    Guid TenantId,
    SubjectType SubjectType,
    Guid SubjectId,
    string SubjectEmail,
    DsrRequestType RequestType,
    string RegulationCode,
    string? RequesterNotes
) : ICommand<string>, IRequireFeature
{
    public string RequiredFeatureName => "Compliance.Enabled";
}  // Returns encrypted DSR ID
