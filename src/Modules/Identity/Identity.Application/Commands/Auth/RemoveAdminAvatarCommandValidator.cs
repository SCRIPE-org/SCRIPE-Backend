using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RemoveAdminAvatarCommand.
/// </summary>
public sealed class RemoveAdminAvatarCommandValidator : AbstractValidator<RemoveAdminAvatarCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveAdminAvatarCommandValidator"/> class.
    /// </summary>
    public RemoveAdminAvatarCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
    }
}
