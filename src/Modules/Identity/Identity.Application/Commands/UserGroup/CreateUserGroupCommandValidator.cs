using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for CreateUserGroupCommand.
/// </summary>
public sealed class CreateUserGroupCommandValidator : AbstractValidator<CreateUserGroupCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreateUserGroupCommandValidator"/> class.
    /// </summary>
    public CreateUserGroupCommandValidator()
    {
        RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.DescriptionEn).MaximumLength(2000).When(v => v.DescriptionEn != null);
        RuleFor(v => v.DescriptionAr).MaximumLength(2000).When(v => v.DescriptionAr != null);
        RuleFor(v => v.RoleIds).NotEmpty();
    }
}
