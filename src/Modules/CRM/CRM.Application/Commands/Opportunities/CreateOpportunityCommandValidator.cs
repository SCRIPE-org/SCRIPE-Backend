using FluentValidation;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// FluentValidation validator for <see cref="CreateOpportunityCommand"/>.
/// </summary>
public sealed class CreateOpportunityCommandValidator : AbstractValidator<CreateOpportunityCommand>
{
    public CreateOpportunityCommandValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty()
            .WithMessage("Title is required.")
            .MaximumLength(240)
            .WithMessage("Title cannot exceed 240 characters.");

        RuleFor(x => x.EstimatedAmount)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Estimated amount must be greater than or equal to 0.");

        When(
            x => x.CurrencyCode is not null,
            () =>
            {
                RuleFor(x => x.CurrencyCode!)
                    .NotEmpty()
                    .WithMessage("Currency code cannot be empty when specified.")
                    .Length(3)
                    .WithMessage("Currency code must be an active 3-character ISO 4217 code.");
            }
        );

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("Idempotency key is required.")
            .MinimumLength(8)
            .WithMessage("Idempotency key must be at least 8 characters.")
            .MaximumLength(128)
            .WithMessage("Idempotency key cannot exceed 128 characters.");

        When(
            x => string.IsNullOrWhiteSpace(x.LeadId),
            () =>
            {
                RuleFor(x => x.DirectCreateRationale)
                    .NotEmpty()
                    .WithMessage(
                        "Direct opportunity creation rationale is required when LeadId is not supplied (D2=B)."
                    )
                    .Must(r => !string.IsNullOrWhiteSpace(r) && r.Trim().Length >= 10)
                    .WithMessage("Direct create rationale must be at least 10 characters.")
                    .MaximumLength(1000)
                    .WithMessage("Direct create rationale cannot exceed 1000 characters.");
            }
        );
    }
}
