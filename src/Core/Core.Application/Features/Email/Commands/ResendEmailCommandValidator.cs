using FluentValidation;

namespace Core.Application.Features.Email.Commands;

/// <summary>
/// Validator for ResendEmailCommand.
/// </summary>
public sealed class ResendEmailCommandValidator : AbstractValidator<ResendEmailCommand>
{
    public ResendEmailCommandValidator()
    {
            RuleFor(v => v.OriginalEmailId).NotEmpty();
    }
}
