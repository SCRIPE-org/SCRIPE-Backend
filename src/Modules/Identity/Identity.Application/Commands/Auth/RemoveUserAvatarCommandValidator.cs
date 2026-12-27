using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RemoveUserAvatarCommand.
/// </summary>
public sealed class RemoveUserAvatarCommandValidator : AbstractValidator<RemoveUserAvatarCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveUserAvatarCommandValidator"/> class.
    /// </summary>
    public RemoveUserAvatarCommandValidator()
    {
        RuleFor(v => v.UserId).NotEmpty();
    }
}
