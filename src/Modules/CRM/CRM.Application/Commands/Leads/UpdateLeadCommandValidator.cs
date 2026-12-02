using CRM.Domain.Enums;
using FluentValidation;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Validator for UpdateLeadCommand.
/// </summary>
public sealed class UpdateLeadCommandValidator : AbstractValidator<UpdateLeadCommand>
{
    public UpdateLeadCommandValidator()
    {
        RuleFor(x => x.LeadId).NotEmpty().WithMessage("Lead ID is required.");

        RuleFor(x => x.ExpectedRowVersion)
            .NotEmpty()
            .WithMessage("ExpectedRowVersion is required for optimistic concurrency.")
            .WithErrorCode("CRM_VALIDATION_FAILED");

        RuleFor(x => x.Title)
            .MaximumLength(200)
            .WithMessage("Lead title cannot exceed 200 characters.")
            .When(x => !string.IsNullOrEmpty(x.Title));

        RuleFor(x => x.FirstName)
            .MaximumLength(100)
            .WithMessage("First name cannot exceed 100 characters.")
            .When(x => !string.IsNullOrEmpty(x.FirstName));

        RuleFor(x => x.LastName)
            .MaximumLength(100)
            .WithMessage("Last name cannot exceed 100 characters.")
            .When(x => !string.IsNullOrEmpty(x.LastName));

        RuleFor(x => x.SubmissionCompanyName)
            .MaximumLength(200)
            .WithMessage("Submission company name cannot exceed 200 characters.")
            .When(x => !string.IsNullOrEmpty(x.SubmissionCompanyName));

        RuleFor(x => x.SubmissionContactName)
            .MaximumLength(200)
            .WithMessage("Submission contact name cannot exceed 200 characters.")
            .When(x => !string.IsNullOrEmpty(x.SubmissionContactName));

        RuleFor(x => x.CompanyName)
            .MaximumLength(200)
            .WithMessage("Company name cannot exceed 200 characters.")
            .When(x => !string.IsNullOrEmpty(x.CompanyName));

        RuleFor(x => x.Email)
            .EmailAddress()
            .WithMessage("Email format is invalid.")
            .MaximumLength(254)
            .WithMessage("Email cannot exceed 254 characters.")
            .When(x => !string.IsNullOrEmpty(x.Email));

        RuleFor(x => x.SubmissionEmail)
            .EmailAddress()
            .WithMessage("Submission email format is invalid.")
            .MaximumLength(254)
            .WithMessage("Submission email cannot exceed 254 characters.")
            .When(x => !string.IsNullOrEmpty(x.SubmissionEmail));

        RuleFor(x => x.Phone)
            .MaximumLength(50)
            .WithMessage("Phone number cannot exceed 50 characters.")
            .When(x => !string.IsNullOrEmpty(x.Phone));

        RuleFor(x => x.SubmissionPhone)
            .MaximumLength(50)
            .WithMessage("Submission phone number cannot exceed 50 characters.")
            .When(x => !string.IsNullOrEmpty(x.SubmissionPhone));

        RuleFor(x => x.SubmissionMessage)
            .MaximumLength(4000)
            .WithMessage("Submission message cannot exceed 4000 characters.")
            .When(x => !string.IsNullOrEmpty(x.SubmissionMessage));

        RuleFor(x => x.Source)
            .MaximumLength(100)
            .WithMessage("Source cannot exceed 100 characters.")
            .When(x => !string.IsNullOrEmpty(x.Source));

        RuleFor(x => x.SourceCode)
            .MaximumLength(100)
            .WithMessage("Source code cannot exceed 100 characters.")
            .When(x => !string.IsNullOrEmpty(x.SourceCode));

        RuleFor(x => x.SourceReference)
            .MaximumLength(256)
            .WithMessage("Source reference cannot exceed 256 characters.")
            .When(x => !string.IsNullOrEmpty(x.SourceReference));

        RuleFor(x => x.Currency)
            .MaximumLength(10)
            .WithMessage("Currency code cannot exceed 10 characters.")
            .When(x => !string.IsNullOrEmpty(x.Currency));

        RuleFor(x => x.EstimatedValue)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Estimated value must be non-negative.")
            .When(x => x.EstimatedValue.HasValue);

        RuleFor(x => x.Notes)
            .MaximumLength(4000)
            .WithMessage("Notes cannot exceed 4000 characters.")
            .When(x => !string.IsNullOrEmpty(x.Notes));

        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(255)
            .WithMessage("IdempotencyKey cannot exceed 255 characters.")
            .When(x => !string.IsNullOrEmpty(x.IdempotencyKey));

        RuleFor(x => x.TargetStatus)
            .Must(status =>
                status
                    is not (
                        CRM.Domain.Enums.LeadStatus.Converted
                        or CRM.Domain.Enums.LeadStatus.Disqualified
                    )
            )
            .When(x => x.TargetStatus.HasValue)
            .WithErrorCode("CRM_VALIDATION_FAILED")
            .WithMessage(
                "Cannot transition lead directly to Converted or Disqualified via update; use the dedicated convert or qualify endpoints."
            );
    }
}
