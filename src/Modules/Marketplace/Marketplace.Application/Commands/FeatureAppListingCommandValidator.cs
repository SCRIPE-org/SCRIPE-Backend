using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for FeatureAppListingCommand.
/// </summary>
public sealed class FeatureAppListingCommandValidator : AbstractValidator<FeatureAppListingCommand>
{
    public FeatureAppListingCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
