using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for CreateAppCategoryCommandValidator.
/// </summary>
public sealed class CreateAppCategoryCommandValidator : AbstractValidator<CreateAppCategoryCommand>
{
    public CreateAppCategoryCommandValidator()
    {
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Icon).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SortOrder).NotEmpty();
        }
}
