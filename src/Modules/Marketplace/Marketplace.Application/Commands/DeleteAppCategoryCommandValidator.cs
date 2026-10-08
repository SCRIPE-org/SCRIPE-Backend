using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for DeleteAppCategoryCommand.
/// </summary>
public sealed class DeleteAppCategoryCommandValidator : AbstractValidator<DeleteAppCategoryCommand>
{
    public DeleteAppCategoryCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
