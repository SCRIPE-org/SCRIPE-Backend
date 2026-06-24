using Compliance.Application.Commands.Consent;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Commands.Regulations;
using Compliance.Application.Commands.Reports;
using Compliance.Application.Commands.Retention;
using FluentValidation;

namespace Compliance.Application.Validators;

/// <summary>
/// Defines utility methods and parameters for the Create Regulation Command Validator component within the identity, billing, or system layers.
/// </summary>
public class CreateRegulationCommandValidator : AbstractValidator<CreateRegulationCommand>
{
    public CreateRegulationCommandValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Regulation code is required.")
            .MaximumLength(50).WithMessage("Regulation code must not exceed 50 characters.")
            .Matches(@"^[A-Z0-9_\-]+$").WithMessage("Regulation code must only contain uppercase letters, digits, hyphens, and underscores.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Regulation name is required.")
            .MaximumLength(200).WithMessage("Regulation name must not exceed 200 characters.");

        RuleFor(x => x.DsrDeadlineDays)
            .GreaterThan(0).WithMessage("DSR deadline days must be a positive number.")
            .LessThanOrEqualTo(365).WithMessage("DSR deadline days cannot exceed 365 days.");

        RuleFor(x => x.ReferenceUrl)
            .MaximumLength(500).When(x => x.ReferenceUrl is not null)
            .WithMessage("Reference URL must not exceed 500 characters.");
    }
}

/// <summary>
/// Defines utility methods and parameters for the Update Regulation Command Validator component within the identity, billing, or system layers.
/// </summary>
public class UpdateRegulationCommandValidator : AbstractValidator<UpdateRegulationCommand>
{
    public UpdateRegulationCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Regulation ID is required.");

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Regulation code is required.")
            .MaximumLength(50).WithMessage("Regulation code must not exceed 50 characters.")
            .Matches(@"^[A-Z0-9_\-]+$").WithMessage("Regulation code must only contain uppercase letters, digits, hyphens, and underscores.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Regulation name is required.")
            .MaximumLength(200).WithMessage("Regulation name must not exceed 200 characters.");

        RuleFor(x => x.DsrDeadlineDays)
            .GreaterThan(0).WithMessage("DSR deadline days must be a positive number.")
            .LessThanOrEqualTo(365).WithMessage("DSR deadline days cannot exceed 365 days.");
    }
}

/// <summary>
/// Defines utility methods and parameters for the Add Consent Purpose Command Validator component within the identity, billing, or system layers.
/// </summary>
public class AddConsentPurposeCommandValidator : AbstractValidator<AddConsentPurposeCommand>
{
    public AddConsentPurposeCommandValidator()
    {
        RuleFor(x => x.RegulationProfileId)
            .NotEmpty().WithMessage("Regulation profile ID is required.");

        RuleFor(x => x.Key)
            .NotEmpty().WithMessage("Purpose key is required.")
            .MaximumLength(100).WithMessage("Purpose key must not exceed 100 characters.")
            .Matches(@"^[a-z0-9_\.\-]+$").WithMessage("Purpose key must use lowercase letters, digits, underscores, dots or hyphens.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Purpose name is required.")
            .MaximumLength(200).WithMessage("Purpose name must not exceed 200 characters.");

        RuleFor(x => x.LegalBasis)
            .NotEmpty().WithMessage("Legal basis is required.")
            .MaximumLength(100).WithMessage("Legal basis must not exceed 100 characters.");

        RuleFor(x => x.SortOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Sort order cannot be negative.");
    }
}

/// <summary>
/// Defines utility methods and parameters for the Update Consent Purpose Command Validator component within the identity, billing, or system layers.
/// </summary>
public class UpdateConsentPurposeCommandValidator : AbstractValidator<UpdateConsentPurposeCommand>
{
    public UpdateConsentPurposeCommandValidator()
    {
        RuleFor(x => x.PurposeId)
            .NotEmpty().WithMessage("Purpose ID is required.");

        RuleFor(x => x.Key)
            .NotEmpty().WithMessage("Purpose key is required.")
            .MaximumLength(100).WithMessage("Purpose key must not exceed 100 characters.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Purpose name is required.")
            .MaximumLength(200).WithMessage("Purpose name must not exceed 200 characters.");

        RuleFor(x => x.LegalBasis)
            .NotEmpty().WithMessage("Legal basis is required.")
            .MaximumLength(100).WithMessage("Legal basis must not exceed 100 characters.");
    }
}
