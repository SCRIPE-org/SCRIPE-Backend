using FluentValidation;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Validator for ConfirmErasureCommandValidator.
/// </summary>
public sealed class ConfirmErasureCommandValidator : AbstractValidator<ConfirmErasureCommand>
{
    public ConfirmErasureCommandValidator()
    {
            RuleFor(v => v.DsrId).NotEmpty();
            RuleFor(v => v.AdminId).NotEmpty();
        }
}
