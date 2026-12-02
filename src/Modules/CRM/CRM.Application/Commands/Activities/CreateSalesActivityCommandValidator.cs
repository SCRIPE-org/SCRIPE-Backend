using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Activities;
using FluentValidation;

namespace CRM.Application.Commands.Activities;

/// <summary>
/// FluentValidation validator for <see cref="CreateSalesActivityCommand"/>.
/// </summary>
public sealed class CreateSalesActivityCommandValidator
    : AbstractValidator<CreateSalesActivityCommand>
{
    /// <summary>
    /// Initializes validation rules for logging a sales activity.
    /// </summary>
    public CreateSalesActivityCommandValidator()
    {
        RuleFor(x => x.ActivityKind).NotEmpty().WithMessage("Activity kind is required.");

        RuleFor(x => x.Summary)
            .NotEmpty()
            .WithMessage("Activity summary is required.")
            .MaximumLength(500)
            .WithMessage("Summary must be 500 characters or fewer.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("Idempotency-Key header is required.")
            .Length(8, 128)
            .WithMessage("Idempotency-Key must be between 8 and 128 characters.");
    }
}
