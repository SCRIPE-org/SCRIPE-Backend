using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for CloneRoleCommandValidator.
/// </summary>
public sealed class CloneRoleCommandValidator : AbstractValidator<CloneRoleCommand>
{
    public CloneRoleCommandValidator()
    {
            RuleFor(v => v.SourceRoleId).NotEmpty();
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DescriptionEn).MaximumLength(200);
            RuleFor(v => v.DescriptionAr).MaximumLength(200);
        }
}
