using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Activities;
using FluentValidation;

namespace CRM.Application.Commands.Activities;

/// <summary>
/// Command to create a WorkManagement follow-up task linked to an existing CRM sales activity.
/// </summary>
public sealed record CreateActivityFollowUpCommand(
    string ActivityId,
    string Title,
    string? Description,
    string AssigneeUserId,
    DateTime? DueAtUtc = null,
    string? IdempotencyKey = null
)
    : ICommand<FollowUpCreatedResponseDto>,
        IRequireFeature,
        IHasRestrictableFields,
        IIdempotentCommand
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
