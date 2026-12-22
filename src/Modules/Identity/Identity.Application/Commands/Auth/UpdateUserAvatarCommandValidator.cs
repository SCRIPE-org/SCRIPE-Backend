using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for UpdateAdminAvatarCommand.
/// </summary>
public sealed class UpdateUserAvatarCommandValidator : AbstractValidator<UpdateUserAvatarCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateAdminAvatarCommandValidator"/> class.
    /// </summary>
    public UpdateUserAvatarCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.FileName).NotEmpty().MaximumLength(200);
    }
}
