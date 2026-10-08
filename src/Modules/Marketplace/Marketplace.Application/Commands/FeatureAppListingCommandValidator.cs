using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for FeatureAppListingCommandValidator.
/// </summary>
public sealed class FeatureAppListingCommandValidator : AbstractValidator<FeatureAppListingCommand>
{
    public FeatureAppListingCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.IsFeatured).NotNull();
        }
}
