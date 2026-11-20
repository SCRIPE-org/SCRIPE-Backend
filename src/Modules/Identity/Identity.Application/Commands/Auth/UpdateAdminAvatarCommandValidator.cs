using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for UpdateAdminAvatarCommand.
/// </summary>
public sealed class UpdateAdminAvatarCommandValidator : AbstractValidator<UpdateAdminAvatarCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateAdminAvatarCommandValidator"/> class.
    /// </summary>
    public UpdateAdminAvatarCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.FileName).NotEmpty().MaximumLength(200);
    }
}
