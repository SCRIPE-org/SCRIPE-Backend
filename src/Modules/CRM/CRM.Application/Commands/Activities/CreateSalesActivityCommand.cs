using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Activities;
using FluentValidation;

namespace CRM.Application.Commands.Activities;

/// <summary>
/// Command to append a new commercial sales activity (Note, CallLog, MeetingLog, CommunicationSent) to the CRM timeline.
/// </summary>
public sealed record CreateSalesActivityCommand(
    string ActivityKind,
    string Summary,
    string? BodyText = null,
    string? LeadId = null,
    string? AccountId = null,
    string? OpportunityId = null,
    bool ContainsPii = false,
    DateTime? OccurredAtUtc = null,
    string? IdempotencyKey = null
) : ICommand<SalesActivityDto>, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    /// <summary>
    /// Idempotency key resolved from the request or ambient HTTP header.
    /// </summary>
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey, allowNonceFallback: true);

    /// <summary>
    /// Allows fallback nonce generation when no explicit idempotency key is provided.
    /// </summary>
    public bool AllowNonceFallback => true;

    /// <summary>
    /// Feature entitlement required to execute this command.
    /// </summary>
    public string RequiredFeatureName => "CRM.Activities.Enabled";

    /// <inheritdoc />
    public string RestrictableResource => "crm.activities";
}
