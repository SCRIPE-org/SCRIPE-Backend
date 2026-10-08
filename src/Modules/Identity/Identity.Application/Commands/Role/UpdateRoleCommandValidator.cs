using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for UpdateRoleCommandValidator.
/// </summary>
public sealed class UpdateRoleCommandValidator : AbstractValidator<UpdateRoleCommand>
{
    public UpdateRoleCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DescriptionEn).MaximumLength(200);
            RuleFor(v => v.DescriptionAr).MaximumLength(200);
            RuleFor(v => v.Priority).NotEmpty();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
