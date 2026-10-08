using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for UpdateAdminAvatarCommandValidator.
/// </summary>
public sealed class UpdateAdminAvatarCommandValidator : AbstractValidator<UpdateAdminAvatarCommand>
{
    public UpdateAdminAvatarCommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
            RuleFor(v => v.ImageStream).NotNull();
            RuleFor(v => v.FileName).NotEmpty().MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
