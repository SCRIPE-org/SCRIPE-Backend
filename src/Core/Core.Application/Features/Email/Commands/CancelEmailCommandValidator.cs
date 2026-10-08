using FluentValidation;

namespace Core.Application.Features.Email.Commands;

/// <summary>
/// Validator for CancelEmailCommand.
/// </summary>
public sealed class CancelEmailCommandValidator : AbstractValidator<CancelEmailCommand>
{
    public CancelEmailCommandValidator()
    {
            RuleFor(v => v.EmailId).NotEmpty();
    }
}
