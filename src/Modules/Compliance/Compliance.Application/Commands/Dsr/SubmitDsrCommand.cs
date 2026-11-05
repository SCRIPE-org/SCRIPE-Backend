using Compliance.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Command payload record used to execute state changes for submit dsr command.
/// Contains fields such as TenantId, SubjectId, SubjectEmail, RegulationCode.
/// </summary>
/// <param name="TenantId">
/// Null submits a platform-level/global DSR (see <see cref="Compliance.Domain.Entities.DataSubjectRequest.TenantId"/>).
/// Only reachable by a genuine platform-level caller, since the feature-check pipeline behavior
/// rejects any other no-tenant caller before this handler runs. Otherwise the submitting tenant.
/// </param>
/// <summary>
/// Represents the SubmitDsrCommand type.
/// </summary>
public sealed record SubmitDsrCommand(
    Guid? TenantId,
    SubjectType SubjectType,
    Guid SubjectId,
    string SubjectEmail,
    DsrRequestType RequestType,
    string RegulationCode,
    string? RequesterNotes
) : ICommand<string>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Compliance.Enabled";
}  // Returns encrypted DSR ID
