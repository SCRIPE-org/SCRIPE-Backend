using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for CreateUserGroupCommandValidator.
/// </summary>
public sealed class CreateUserGroupCommandValidator : AbstractValidator<CreateUserGroupCommand>
{
    public CreateUserGroupCommandValidator()
    {
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DescriptionEn).MaximumLength(200);
            RuleFor(v => v.DescriptionAr).MaximumLength(200);
            RuleFor(v => v.RoleIds).NotNull();
        }
}
