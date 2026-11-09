using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Activities;
using FluentValidation;

namespace CRM.Application.Commands.Activities;

/// <summary>
/// FluentValidation validator for <see cref="CreateActivityFollowUpCommand"/>.
/// </summary>
public sealed class CreateActivityFollowUpCommandValidator
    : AbstractValidator<CreateActivityFollowUpCommand>
{
    /// <summary>
    /// Initializes validation rules for creating an activity follow-up task.
    /// </summary>
    public CreateActivityFollowUpCommandValidator()
    {
        RuleFor(x => x.ActivityId).NotEmpty().WithMessage("Activity ID is required.");

        RuleFor(x => x.Title)
            .NotEmpty()
            .WithMessage("Follow-up title is required.")
            .MaximumLength(200)
            .WithMessage("Follow-up title must be 200 characters or fewer.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("Idempotency-Key header is required.")
            .Length(8, 128)
            .WithMessage("Idempotency-Key must be between 8 and 128 characters.");
    }
}
