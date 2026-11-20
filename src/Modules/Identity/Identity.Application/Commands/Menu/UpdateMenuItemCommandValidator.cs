using FluentValidation;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Validator for UpdateMenuItemCommand.
/// </summary>
public sealed class UpdateMenuItemCommandValidator : AbstractValidator<UpdateMenuItemCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateMenuItemCommandValidator"/> class.
    /// </summary>
    public UpdateMenuItemCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
        RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Href).MaximumLength(200).When(v => v.Href != null);
        RuleFor(v => v.Icon).MaximumLength(200).When(v => v.Icon != null);
        RuleFor(v => v.Resource).MaximumLength(200).When(v => v.Resource != null);
        RuleFor(v => v.TenantScopeJson).MaximumLength(200).When(v => v.TenantScopeJson != null);
        RuleFor(v => v.FeatureFlag).MaximumLength(200).When(v => v.FeatureFlag != null);
    }
}
