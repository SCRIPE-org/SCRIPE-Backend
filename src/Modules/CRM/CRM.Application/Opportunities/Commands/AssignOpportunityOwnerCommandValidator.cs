using FluentValidation;

namespace CRM.Application.Opportunities.Commands;

/// <summary>
/// FluentValidation validator for <see cref="AssignOpportunityOwnerCommand"/>.
/// </summary>
public sealed class AssignOpportunityOwnerCommandValidator : AbstractValidator<AssignOpportunityOwnerCommand>
{
    public AssignOpportunityOwnerCommandValidator()
    {
        RuleFor(x => x.OpportunityId)
            .NotEmpty()
            .WithMessage("Opportunity ID is required.");

        RuleFor(x => x.OwnerUserId)
            .NotEmpty()
            .WithMessage("Owner User ID is required.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("Idempotency key is required.")
            .Length(8, 128)
            .WithMessage("Idempotency key must be between 8 and 128 characters.");
    }
}
