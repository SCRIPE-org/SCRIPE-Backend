using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for CreateMenuItemCommandValidator.
/// </summary>
public sealed class CreateMenuItemCommandValidator : AbstractValidator<CreateMenuItemCommand>
{
    public CreateMenuItemCommandValidator()
    {
            RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Href).MaximumLength(200);
            RuleFor(v => v.Icon).MaximumLength(200);
            RuleFor(v => v.Order).NotEmpty();
            RuleFor(v => v.Resource).MaximumLength(200);
            RuleFor(v => v.TenantScopeJson).MaximumLength(200);
            RuleFor(v => v.FeatureFlag).MaximumLength(200);
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.false).NotNull();
        }
}
