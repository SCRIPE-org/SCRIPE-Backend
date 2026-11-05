using Compliance.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Compliance.Application.Commands.Consent;

/// <summary>
/// Command payload record used to execute state changes for record consent command.
/// Contains fields such as TenantId, SubjectId, PurposeId, ConsentVersion.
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
) : ICommand, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Compliance.Enabled";
}
