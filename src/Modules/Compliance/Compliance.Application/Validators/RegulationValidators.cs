using Compliance.Application.Commands.Consent;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Commands.Regulations;
using Compliance.Application.Commands.Reports;
using Compliance.Application.Commands.Retention;
using FluentValidation;

namespace Compliance.Application.Validators;

/// <summary>
/// Validator for CreateRegulationCommand.
/// </summary>
public sealed class CreateRegulationCommandValidator : AbstractValidator<CreateRegulationCommand>
{
    public CreateRegulationCommandValidator()
    {
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Jurisdiction).MaximumLength(200).When(v => v.Jurisdiction != null);
            RuleFor(v => v.DefaultRetentionJson).MaximumLength(200).When(v => v.DefaultRetentionJson != null);
            RuleFor(v => v.ReferenceUrl).MaximumLength(200).When(v => v.ReferenceUrl != null);
    }
}

/// <summary>
/// Validator for UpdateRegulationCommand.
/// </summary>
public sealed class UpdateRegulationCommandValidator : AbstractValidator<UpdateRegulationCommand>
{
    public UpdateRegulationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Jurisdiction).MaximumLength(200).When(v => v.Jurisdiction != null);
            RuleFor(v => v.DefaultRetentionJson).MaximumLength(200).When(v => v.DefaultRetentionJson != null);
            RuleFor(v => v.ReferenceUrl).MaximumLength(200).When(v => v.ReferenceUrl != null);
    }
}

/// <summary>
/// Validator for AddConsentPurposeCommand.
/// </summary>
public sealed class AddConsentPurposeCommandValidator : AbstractValidator<AddConsentPurposeCommand>
{
    public AddConsentPurposeCommandValidator()
    {
            RuleFor(v => v.RegulationProfileId).NotEmpty();
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.LegalBasis).NotEmpty().MaximumLength(200);
    }
}

/// <summary>
/// Validator for UpdateConsentPurposeCommand.
/// </summary>
public sealed class UpdateConsentPurposeCommandValidator : AbstractValidator<UpdateConsentPurposeCommand>
{
    public UpdateConsentPurposeCommandValidator()
    {
            RuleFor(v => v.PurposeId).NotEmpty();
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.LegalBasis).NotEmpty().MaximumLength(200);
    }
}
