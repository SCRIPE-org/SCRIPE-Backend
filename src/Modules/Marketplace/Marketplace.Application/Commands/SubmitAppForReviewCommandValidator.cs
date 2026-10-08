using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for SubmitAppForReviewCommandValidator.
/// </summary>
public sealed class SubmitAppForReviewCommandValidator : AbstractValidator<SubmitAppForReviewCommand>
{
    public SubmitAppForReviewCommandValidator()
    {
            RuleFor(v => v.AppListingId).NotEmpty();
            RuleFor(v => v.PluginVersionId).NotEmpty();
            RuleFor(v => v.null).NotNull();
        }
}
