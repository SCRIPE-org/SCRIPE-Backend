using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Activities.DTOs;
using FluentValidation;

namespace CRM.Application.Activities.Commands;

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
) : IRequest<Result<SalesActivityDto>>, IRequireFeature, IIdempotentCommand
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
/// FluentValidation validator for <see cref="CreateSalesActivityCommand"/>.
/// </summary>
public sealed class CreateSalesActivityCommandValidator : AbstractValidator<CreateSalesActivityCommand>
{
    /// <summary>
    /// Initializes validation rules for logging a sales activity.
    /// </summary>
    public CreateSalesActivityCommandValidator()
    {
        RuleFor(x => x.ActivityKind)
            .NotEmpty().WithMessage("Activity kind is required.");

        RuleFor(x => x.Summary)
            .NotEmpty().WithMessage("Activity summary is required.")
            .MaximumLength(500).WithMessage("Summary must be 500 characters or fewer.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty().WithMessage("Idempotency-Key header is required.")
            .Length(8, 128).WithMessage("Idempotency-Key must be between 8 and 128 characters.");
    }
}
