using FluentValidation;

namespace Compliance.Application.Commands.Dsr;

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
