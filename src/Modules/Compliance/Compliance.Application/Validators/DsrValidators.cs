using Compliance.Application.Commands.Consent;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Commands.Regulations;
using Compliance.Application.Commands.Reports;
using Compliance.Application.Commands.Retention;
using FluentValidation;

namespace Compliance.Application.Validators;

/// <summary>
/// Validator for SubmitDsrCommand.
/// </summary>
public sealed class SubmitDsrCommandValidator : AbstractValidator<SubmitDsrCommand>
{
    public SubmitDsrCommandValidator()
    {
            RuleFor(v => v.SubjectId).NotEmpty();
            RuleFor(v => v.SubjectEmail).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RegulationCode).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RequesterNotes).MaximumLength(2000).When(v => v.RequesterNotes != null);
    }
}

/// <summary>
/// Validator for ReviewDsrCommand.
/// </summary>
public sealed class ReviewDsrCommandValidator : AbstractValidator<ReviewDsrCommand>
{
    public ReviewDsrCommandValidator()
    {
            RuleFor(v => v.DsrId).NotEmpty();
            RuleFor(v => v.ReviewingAdminId).NotEmpty();
            RuleFor(v => v.Resolution).MaximumLength(200).When(v => v.Resolution != null);
    }
}

/// <summary>
/// Validator for CancelDsrCommand.
/// </summary>
public sealed class CancelDsrCommandValidator : AbstractValidator<CancelDsrCommand>
{
    public CancelDsrCommandValidator()
    {
            RuleFor(v => v.DsrId).NotEmpty();
            RuleFor(v => v.CancelledByAdminId).NotEmpty();
            RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}

/// <summary>
/// Validator for ConfirmErasureCommand.
/// </summary>
public sealed class ConfirmErasureCommandValidator : AbstractValidator<ConfirmErasureCommand>
{
    public ConfirmErasureCommandValidator()
    {
            RuleFor(v => v.DsrId).NotEmpty();
            RuleFor(v => v.AdminId).NotEmpty();
    }
}
