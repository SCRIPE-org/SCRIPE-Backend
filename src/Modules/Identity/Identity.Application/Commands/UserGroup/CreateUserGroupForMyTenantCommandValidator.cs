using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for CreateUserGroupForMyTenantCommandValidator.
/// </summary>
public sealed class CreateUserGroupForMyTenantCommandValidator : AbstractValidator<CreateUserGroupForMyTenantCommand>
{
    public CreateUserGroupForMyTenantCommandValidator()
    {
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DescriptionEn).MaximumLength(200);
            RuleFor(v => v.DescriptionAr).MaximumLength(200);
            RuleFor(v => v.RoleIds).NotNull();
        }
}
