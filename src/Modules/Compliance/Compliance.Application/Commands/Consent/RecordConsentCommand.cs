using Compliance.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Consent;

/// <summary>
/// Command to record consent.
/// </summary>
public sealed record RecordConsentCommand(
    Guid TenantId,
    SubjectType SubjectType,
    Guid SubjectId,
    Guid PurposeId,
    ConsentAction Action,
    string ConsentVersion,
    string? IpAddress,
    string? UserAgent,
    string CollectionMethod
) : ICommand;
