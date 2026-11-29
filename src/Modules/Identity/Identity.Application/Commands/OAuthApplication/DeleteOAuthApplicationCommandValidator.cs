using FluentValidation;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Validator for DeleteOAuthApplicationCommand.
/// </summary>
public sealed class DeleteOAuthApplicationCommandValidator
    : AbstractValidator<DeleteOAuthApplicationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteOAuthApplicationCommandValidator"/> class.
    /// </summary>
    public DeleteOAuthApplicationCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
