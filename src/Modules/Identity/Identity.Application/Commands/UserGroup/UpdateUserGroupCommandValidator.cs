using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for UpdateUserGroupCommand.
/// </summary>
public sealed class UpdateUserGroupCommandValidator : AbstractValidator<UpdateUserGroupCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateUserGroupCommandValidator"/> class.
    /// </summary>
    public UpdateUserGroupCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
        RuleFor(v => v.DescriptionEn).MaximumLength(2000).When(v => v.DescriptionEn != null);
        RuleFor(v => v.DescriptionAr).MaximumLength(2000).When(v => v.DescriptionAr != null);
        RuleFor(v => v.RoleIds).NotEmpty();
    }
}
