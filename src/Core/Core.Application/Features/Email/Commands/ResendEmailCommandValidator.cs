using FluentValidation;

namespace Core.Application.Features.Email.Commands;

/// <summary>
/// Validator for ResendEmailCommandValidator.
/// </summary>
public sealed class ResendEmailCommandValidator : AbstractValidator<ResendEmailCommand>
{
    public ResendEmailCommandValidator()
    {
            RuleFor(v => v.OriginalEmailId).NotEmpty().MaximumLength(200);
        }
}
