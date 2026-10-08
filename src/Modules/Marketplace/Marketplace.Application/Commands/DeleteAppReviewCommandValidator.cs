using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for DeleteAppReviewCommandValidator.
/// </summary>
public sealed class DeleteAppReviewCommandValidator : AbstractValidator<DeleteAppReviewCommand>
{
    public DeleteAppReviewCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
        }
}
