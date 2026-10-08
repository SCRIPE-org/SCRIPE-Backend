using Compliance.Application.Commands.Consent;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Commands.Regulations;
using Compliance.Application.Commands.Reports;
using Compliance.Application.Commands.Retention;
using FluentValidation;

namespace Compliance.Application.Validators;

/// <summary>
/// Defines utility methods and parameters for the Submit Dsr Command Validator component within the identity, billing, or system layers.
/// </summary>
public class SubmitDsrCommandValidator : AbstractValidator<SubmitDsrCommand>
{
    public SubmitDsrCommandValidator()
    {
            RuleFor(v => v.SubjectType).NotNull();
            RuleFor(v => v.SubjectId).NotEmpty();
            RuleFor(v => v.SubjectEmail).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RequestType).NotNull();
            RuleFor(v => v.RegulationCode).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RequesterNotes).MaximumLength(200);
        }
}

/// <summary>
/// Defines utility methods and parameters for the Review Dsr Command Validator component within the identity, billing, or system layers.
/// </summary>
public class ReviewDsrCommandValidator : AbstractValidator<ReviewDsrCommand>
{
    public ReviewDsrCommandValidator()
    {
            RuleFor(v => v.DsrId).NotEmpty();
            RuleFor(v => v.IsApproved).NotNull();
            RuleFor(v => v.ReviewingAdminId).NotEmpty();
            RuleFor(v => v.Resolution).MaximumLength(200);
        }
}

/// <summary>
/// Defines utility methods and parameters for the Cancel Dsr Command Validator component within the identity, billing, or system layers.
/// </summary>
public class CancelDsrCommandValidator : AbstractValidator<CancelDsrCommand>
{
    public CancelDsrCommandValidator()
    {
            RuleFor(v => v.DsrId).NotEmpty();
            RuleFor(v => v.CancelledByAdminId).NotEmpty();
            RuleFor(v => v.Reason).MaximumLength(200);
        }
}

/// <summary>
/// Defines utility methods and parameters for the Confirm Erasure Command Validator component within the identity, billing, or system layers.
/// </summary>
public class ConfirmErasureCommandValidator : AbstractValidator<ConfirmErasureCommand>
{
    public ConfirmErasureCommandValidator()
    {
            RuleFor(v => v.DsrId).NotEmpty();
            RuleFor(v => v.AdminId).NotEmpty();
        }
}
