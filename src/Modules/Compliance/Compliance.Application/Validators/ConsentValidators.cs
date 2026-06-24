using Compliance.Application.Commands.Consent;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Commands.Regulations;
using Compliance.Application.Commands.Reports;
using Compliance.Application.Commands.Retention;
using FluentValidation;

namespace Compliance.Application.Validators;

/// <summary>
/// Defines utility methods and parameters for the Record Consent Command Validator component within the identity, billing, or system layers.
/// </summary>
public class RecordConsentCommandValidator : AbstractValidator<RecordConsentCommand>
{
    public RecordConsentCommandValidator()
    {
        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("Tenant ID is required.");

        RuleFor(x => x.SubjectId)
            .NotEmpty().WithMessage("Subject ID is required.");

        RuleFor(x => x.PurposeId)
            .NotEmpty().WithMessage("Purpose ID is required.");

        RuleFor(x => x.Action)
            .IsInEnum().WithMessage("Invalid consent action. Must be Granted or Withdrawn.");

        RuleFor(x => x.ConsentVersion)
            .NotEmpty().WithMessage("Consent version is required.")
            .MaximumLength(50).WithMessage("Consent version must not exceed 50 characters.");

        RuleFor(x => x.CollectionMethod)
            .NotEmpty().WithMessage("Collection method is required.")
            .MaximumLength(100).WithMessage("Collection method must not exceed 100 characters.");
    }
}
