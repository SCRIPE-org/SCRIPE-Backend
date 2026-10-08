using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RemoveAdminAvatarCommand.
/// </summary>
public sealed class RemoveAdminAvatarCommandValidator : AbstractValidator<RemoveAdminAvatarCommand>
{
    public RemoveAdminAvatarCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
    }
}
