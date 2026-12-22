using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RemoveAdminAvatarCommand.
/// </summary>
public sealed class RemoveUserAvatarCommandValidator : AbstractValidator<RemoveUserAvatarCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveAdminAvatarCommandValidator"/> class.
    /// </summary>
    public RemoveUserAvatarCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
    }
}
