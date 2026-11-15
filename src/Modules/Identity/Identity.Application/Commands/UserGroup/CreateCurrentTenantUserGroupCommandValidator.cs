using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for CreateCurrentTenantUserGroupCommand.
/// </summary>
public sealed class CreateCurrentTenantUserGroupCommandValidator
    : AbstractValidator<CreateCurrentTenantUserGroupCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreateCurrentTenantUserGroupCommandValidator"/> class.
    /// </summary>
    public CreateCurrentTenantUserGroupCommandValidator()
    {
        RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.DescriptionEn).MaximumLength(2000).When(v => v.DescriptionEn != null);
        RuleFor(v => v.DescriptionAr).MaximumLength(2000).When(v => v.DescriptionAr != null);
        RuleFor(v => v.RoleIds).NotEmpty();
    }
}
