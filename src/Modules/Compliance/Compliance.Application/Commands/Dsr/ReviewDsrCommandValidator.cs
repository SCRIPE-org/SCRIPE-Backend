using FluentValidation;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Validator for ReviewDsrCommandValidator.
/// </summary>
public sealed class ReviewDsrCommandValidator : AbstractValidator<ReviewDsrCommand>
{
    public ReviewDsrCommandValidator()
    {
            RuleFor(v => v.DsrId).NotEmpty();
            RuleFor(v => v.IsApproved).NotNull();
            RuleFor(v => v.ReviewingAdminId).NotEmpty();
            RuleFor(v => v.Resolution).MaximumLength(200);
        }
}
