using FluentValidation;

namespace CRM.Application.Opportunities.Commands;

/// <summary>
/// FluentValidation validator for <see cref="ReopenOpportunityCommand"/>.
/// </summary>
public sealed class ReopenOpportunityCommandValidator : AbstractValidator<ReopenOpportunityCommand>
{
    public ReopenOpportunityCommandValidator()
    {
        RuleFor(x => x.OpportunityId)
            .NotEmpty()
            .WithMessage("Opportunity ID is required.");

        RuleFor(x => x.Reason)
            .NotEmpty()
            .WithMessage("A reason for reopening is required.")
            .Must(r => !string.IsNullOrWhiteSpace(r) && r.Trim().Length >= 5)
            .WithMessage("Reopen reason must be at least 5 characters.")
            .MaximumLength(2000)
            .WithMessage("Reopen reason cannot exceed 2000 characters.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("Idempotency key is required.")
            .Length(8, 128)
            .WithMessage("Idempotency key must be between 8 and 128 characters.");
    }
}
