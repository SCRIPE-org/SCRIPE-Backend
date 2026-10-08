using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for CreateUserGroupForMyTenantCommand.
/// </summary>
public sealed class CreateUserGroupForMyTenantCommandValidator : AbstractValidator<CreateUserGroupForMyTenantCommand>
{
    public CreateUserGroupForMyTenantCommandValidator()
    {
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DescriptionEn).MaximumLength(2000).When(v => v.DescriptionEn != null);
            RuleFor(v => v.DescriptionAr).MaximumLength(2000).When(v => v.DescriptionAr != null);
            RuleFor(v => v.RoleIds).NotEmpty();
    }
}
