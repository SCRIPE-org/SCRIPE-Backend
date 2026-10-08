using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for CreateAppReviewCommandValidator.
/// </summary>
public sealed class CreateAppReviewCommandValidator : AbstractValidator<CreateAppReviewCommand>
{
    public CreateAppReviewCommandValidator()
    {
            RuleFor(v => v.AppListingId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.UserId).NotEmpty();
            RuleFor(v => v.Rating).NotEmpty();
            RuleFor(v => v.Title).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Content).NotEmpty().MaximumLength(200);
        }
}
