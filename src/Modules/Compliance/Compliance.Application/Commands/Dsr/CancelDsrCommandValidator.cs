using FluentValidation;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Validator for CancelDsrCommandValidator.
/// </summary>
public sealed class CancelDsrCommandValidator : AbstractValidator<CancelDsrCommand>
{
    public CancelDsrCommandValidator()
    {
            RuleFor(v => v.DsrId).NotEmpty();
            RuleFor(v => v.CancelledByAdminId).NotEmpty();
            RuleFor(v => v.Reason).MaximumLength(200);
        }
}
