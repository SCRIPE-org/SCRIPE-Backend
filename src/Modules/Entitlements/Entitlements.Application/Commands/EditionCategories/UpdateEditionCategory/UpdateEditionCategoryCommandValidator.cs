using FluentValidation;

namespace Entitlements.Application.Commands.EditionCategories.UpdateEditionCategory;

/// <summary>
/// Validator for UpdateEditionCategoryCommandValidator.
/// </summary>
public sealed class UpdateEditionCategoryCommandValidator : AbstractValidator<UpdateEditionCategoryCommand>
{
    public UpdateEditionCategoryCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DisplayNameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DisplayNameAr).MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.SortOrder).NotEmpty();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
