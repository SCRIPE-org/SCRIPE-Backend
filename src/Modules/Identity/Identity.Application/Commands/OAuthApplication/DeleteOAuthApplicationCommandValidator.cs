using FluentValidation;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Validator for DeleteOAuthApplicationCommandValidator.
/// </summary>
public sealed class DeleteOAuthApplicationCommandValidator : AbstractValidator<DeleteOAuthApplicationCommand>
{
    public DeleteOAuthApplicationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
