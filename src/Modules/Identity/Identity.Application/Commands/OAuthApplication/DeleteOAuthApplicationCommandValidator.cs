using FluentValidation;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Validator for DeleteOAuthApplicationCommand.
/// </summary>
public sealed class DeleteOAuthApplicationCommandValidator
    : AbstractValidator<DeleteOAuthApplicationCommand>
{
    public DeleteOAuthApplicationCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
