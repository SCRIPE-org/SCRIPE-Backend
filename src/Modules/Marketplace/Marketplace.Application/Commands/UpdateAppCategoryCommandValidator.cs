using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for UpdateAppCategoryCommandValidator.
/// </summary>
public sealed class UpdateAppCategoryCommandValidator : AbstractValidator<UpdateAppCategoryCommand>
{
    public UpdateAppCategoryCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Slug).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Icon).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SortOrder).NotEmpty();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
