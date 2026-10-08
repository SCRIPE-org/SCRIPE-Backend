using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for UpdateAdminAvatarCommand.
/// </summary>
public sealed class UpdateAdminAvatarCommandValidator : AbstractValidator<UpdateAdminAvatarCommand>
{
    public UpdateAdminAvatarCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
            RuleFor(v => v.FileName).NotEmpty().MaximumLength(200);
    }
}
