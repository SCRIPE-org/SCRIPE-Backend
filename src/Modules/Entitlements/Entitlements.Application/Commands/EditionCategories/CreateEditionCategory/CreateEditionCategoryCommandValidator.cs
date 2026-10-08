using FluentValidation;

namespace Entitlements.Application.Commands.EditionCategories.CreateEditionCategory;

/// <summary>
/// Validator for CreateEditionCategoryCommandValidator.
/// </summary>
public sealed class CreateEditionCategoryCommandValidator : AbstractValidator<CreateEditionCategoryCommand>
{
    public CreateEditionCategoryCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DisplayNameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DisplayNameAr).MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.SortOrder).NotEmpty();
        }
}
