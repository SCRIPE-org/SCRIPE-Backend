using FluentValidation;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Validator for CreateTaxCategoryCommandValidator.
/// </summary>
public sealed class CreateTaxCategoryCommandValidator : AbstractValidator<CreateTaxCategoryCommand>
{
    public CreateTaxCategoryCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RatePercentage).NotEmpty();
            RuleFor(v => v.IsInclusive).NotNull();
        }
}
