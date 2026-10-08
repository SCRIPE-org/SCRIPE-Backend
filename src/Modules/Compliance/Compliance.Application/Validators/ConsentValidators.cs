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
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.SubjectType).NotNull();
            RuleFor(v => v.SubjectId).NotEmpty();
            RuleFor(v => v.PurposeId).NotEmpty();
            RuleFor(v => v.Action).NotNull();
            RuleFor(v => v.ConsentVersion).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IpAddress).MaximumLength(200);
            RuleFor(v => v.UserAgent).MaximumLength(200);
            RuleFor(v => v.CollectionMethod).NotEmpty().MaximumLength(200);
        }
}
