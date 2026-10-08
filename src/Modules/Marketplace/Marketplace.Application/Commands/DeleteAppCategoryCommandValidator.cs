using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for DeleteAppCategoryCommandValidator.
/// </summary>
public sealed class DeleteAppCategoryCommandValidator : AbstractValidator<DeleteAppCategoryCommand>
{
    public DeleteAppCategoryCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
        }
}
