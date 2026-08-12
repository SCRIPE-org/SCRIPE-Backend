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
        // TenantId is intentionally unvalidated here: null is a legitimate request for a
        // platform-level/global DSR (DataSubjectRequest.TenantId), reachable only by a genuine
        // platform-level caller since the feature-check pipeline behavior rejects any other
        // no-tenant caller upstream. A NotEmpty() rule on this nullable field would reject that
        // null before the handler's Pattern-B quota skip ever runs, re-breaking the fix. The
        // field is never client-supplied (the controller derives it from the authenticated
        // context), so there is no untrusted input to validate here.

        RuleFor(x => x.SubjectId)
            .NotEmpty().WithMessage("Subject ID is required.");

        RuleFor(x => x.SubjectEmail)
            .NotEmpty().WithMessage("Subject email is required.")
            .EmailAddress().WithMessage("Subject email must be a valid email address.")
            .MaximumLength(320).WithMessage("Subject email must not exceed 320 characters.");

        RuleFor(x => x.RequestType)
            .IsInEnum().WithMessage("Invalid DSR request type.");

        RuleFor(x => x.RegulationCode)
            .NotEmpty().WithMessage("Regulation code is required.")
            .MaximumLength(50).WithMessage("Regulation code must not exceed 50 characters.");

        RuleFor(x => x.RequesterNotes)
            .MaximumLength(2000).When(x => x.RequesterNotes is not null)
            .WithMessage("Requester notes must not exceed 2000 characters.");
    }
}

/// <summary>
/// Defines utility methods and parameters for the Review Dsr Command Validator component within the identity, billing, or system layers.
/// </summary>
public class ReviewDsrCommandValidator : AbstractValidator<ReviewDsrCommand>
{
    public ReviewDsrCommandValidator()
    {
        RuleFor(x => x.DsrId)
            .NotEmpty().WithMessage("DSR ID is required.");

        RuleFor(x => x.ReviewingAdminId)
            .NotEmpty().WithMessage("Reviewing admin ID is required.");

        RuleFor(x => x.Resolution)
            .MaximumLength(2000).When(x => x.Resolution is not null)
            .WithMessage("Resolution notes must not exceed 2000 characters.");
    }
}

/// <summary>
/// Defines utility methods and parameters for the Cancel Dsr Command Validator component within the identity, billing, or system layers.
/// </summary>
public class CancelDsrCommandValidator : AbstractValidator<CancelDsrCommand>
{
    public CancelDsrCommandValidator()
    {
        RuleFor(x => x.DsrId)
            .NotEmpty().WithMessage("DSR ID is required.");

        RuleFor(x => x.CancelledByAdminId)
            .NotEmpty().WithMessage("Cancelling admin ID is required.");

        RuleFor(x => x.Reason)
            .MaximumLength(1000).When(x => x.Reason is not null)
            .WithMessage("Cancellation reason must not exceed 1000 characters.");
    }
}

/// <summary>
/// Defines utility methods and parameters for the Confirm Erasure Command Validator component within the identity, billing, or system layers.
/// </summary>
public class ConfirmErasureCommandValidator : AbstractValidator<ConfirmErasureCommand>
{
    public ConfirmErasureCommandValidator()
    {
        RuleFor(x => x.DsrId)
            .NotEmpty().WithMessage("DSR ID is required.");

        RuleFor(x => x.AdminId)
            .NotEmpty().WithMessage("Admin ID is required for erasure confirmation.");
    }
}
