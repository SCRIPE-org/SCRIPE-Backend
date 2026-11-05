using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Activities.DTOs;
using FluentValidation;

namespace CRM.Application.Activities.Commands;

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
) : IRequest<Result<FollowUpCreatedResponseDto>>, IRequireFeature, IIdempotentCommand
{
    /// <summary>
    /// Idempotency key resolved from the request or ambient HTTP header.
    /// </summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey, allowNonceFallback: true);

    /// <summary>
    /// Allows fallback nonce generation when no explicit idempotency key is provided.
    /// </summary>
    public bool AllowNonceFallback => true;

    /// <summary>
    /// Feature entitlement required to execute this command.
    /// </summary>
    public string RequiredFeatureName => "CRM.Activities.Enabled";
}

/// <summary>
/// FluentValidation validator for <see cref="CreateActivityFollowUpCommand"/>.
/// </summary>
public sealed class CreateActivityFollowUpCommandValidator : AbstractValidator<CreateActivityFollowUpCommand>
{
    /// <summary>
    /// Initializes validation rules for creating an activity follow-up task.
    /// </summary>
    public CreateActivityFollowUpCommandValidator()
    {
        RuleFor(x => x.ActivityId)
            .NotEmpty().WithMessage("Activity ID is required.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Follow-up title is required.")
            .MaximumLength(200).WithMessage("Follow-up title must be 200 characters or fewer.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty().WithMessage("Idempotency-Key header is required.")
            .Length(8, 128).WithMessage("Idempotency-Key must be between 8 and 128 characters.");
    }
}
