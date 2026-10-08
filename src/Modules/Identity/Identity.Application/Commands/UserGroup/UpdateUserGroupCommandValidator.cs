using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for UpdateUserGroupCommandValidator.
/// </summary>
public sealed class UpdateUserGroupCommandValidator : AbstractValidator<UpdateUserGroupCommand>
{
    public UpdateUserGroupCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DescriptionEn).MaximumLength(200);
            RuleFor(v => v.DescriptionAr).MaximumLength(200);
            RuleFor(v => v.RoleIds).NotNull();
            RuleFor(v => v.IsActive).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
