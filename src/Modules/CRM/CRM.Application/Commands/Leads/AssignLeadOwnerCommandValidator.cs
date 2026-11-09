using FluentValidation;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Validator for AssignLeadOwnerCommand.
/// </summary>
public sealed class AssignLeadOwnerCommandValidator : AbstractValidator<AssignLeadOwnerCommand>
{
    public AssignLeadOwnerCommandValidator()
    {
        RuleFor(x => x.LeadId).NotEmpty().WithMessage("Lead ID is required.");

        RuleFor(x => x.OwnerUserId).NotEmpty().WithMessage("Owner user ID is required.");

        RuleFor(x => x.ExpectedRowVersion)
            .NotEmpty()
            .WithMessage("ExpectedRowVersion is required for optimistic concurrency.")
            .WithErrorCode("CRM_VALIDATION_FAILED");

        RuleFor(x => x.AssignmentReason)
            .MaximumLength(500)
            .WithMessage("Assignment reason cannot exceed 500 characters.")
            .When(x => !string.IsNullOrEmpty(x.AssignmentReason));

        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(255)
            .WithMessage("IdempotencyKey cannot exceed 255 characters.")
            .When(x => !string.IsNullOrEmpty(x.IdempotencyKey));
    }
}
