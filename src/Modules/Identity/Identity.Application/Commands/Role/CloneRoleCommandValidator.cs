using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for CloneRoleCommand.
/// </summary>
public sealed class CloneRoleCommandValidator : AbstractValidator<CloneRoleCommand>
{
    public CloneRoleCommandValidator()
    {
            RuleFor(v => v.SourceRoleId).NotEmpty();
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DescriptionEn).MaximumLength(2000).When(v => v.DescriptionEn != null);
            RuleFor(v => v.DescriptionAr).MaximumLength(2000).When(v => v.DescriptionAr != null);
    }
}
