using FluentValidation;

namespace Entitlements.Application.Commands.EditionCategories.DeleteEditionCategory;

/// <summary>
/// Validator for DeleteEditionCategoryCommandValidator.
/// </summary>
public sealed class DeleteEditionCategoryCommandValidator : AbstractValidator<DeleteEditionCategoryCommand>
{
    public DeleteEditionCategoryCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
