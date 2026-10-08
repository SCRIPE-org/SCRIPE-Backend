using FluentValidation;

namespace Entitlements.Application.Commands.EditionCategories.UpdateEditionCategory;

/// <summary>
/// Validator for UpdateEditionCategoryCommand.
/// </summary>
public sealed class UpdateEditionCategoryCommandValidator : AbstractValidator<UpdateEditionCategoryCommand>
{
    public UpdateEditionCategoryCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DisplayNameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DisplayNameAr).MaximumLength(200).When(v => v.DisplayNameAr != null);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
    }
}
