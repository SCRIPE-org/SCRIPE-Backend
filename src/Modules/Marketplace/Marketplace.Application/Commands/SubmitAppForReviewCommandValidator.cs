using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for SubmitAppForReviewCommand.
/// </summary>
public sealed class SubmitAppForReviewCommandValidator : AbstractValidator<SubmitAppForReviewCommand>
{
    public SubmitAppForReviewCommandValidator()
    {
            RuleFor(v => v.AppListingId).NotEmpty();
            RuleFor(v => v.PluginVersionId).NotEmpty();
            RuleFor(v => v.ManifestJson).MaximumLength(200).When(v => v.ManifestJson != null);
    }
}
