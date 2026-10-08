using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for UpdateMenuItemCommandValidator.
/// </summary>
public sealed class UpdateMenuItemCommandValidator : AbstractValidator<UpdateMenuItemCommand>
{
    public UpdateMenuItemCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Href).MaximumLength(200);
            RuleFor(v => v.Icon).MaximumLength(200);
            RuleFor(v => v.Order).NotEmpty();
            RuleFor(v => v.Resource).MaximumLength(200);
            RuleFor(v => v.TenantScopeJson).MaximumLength(200);
            RuleFor(v => v.FeatureFlag).MaximumLength(200);
            RuleFor(v => v.IsActive).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.false).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
