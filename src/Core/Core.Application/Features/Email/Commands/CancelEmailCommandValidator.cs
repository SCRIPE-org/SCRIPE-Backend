using FluentValidation;

namespace Core.Application.Features.Email.Commands;

/// <summary>
/// Validator for CancelEmailCommandValidator.
/// </summary>
public sealed class CancelEmailCommandValidator : AbstractValidator<CancelEmailCommand>
{
    public CancelEmailCommandValidator()
    {
            RuleFor(v => v.EmailId).NotEmpty().MaximumLength(200);
        }
}
