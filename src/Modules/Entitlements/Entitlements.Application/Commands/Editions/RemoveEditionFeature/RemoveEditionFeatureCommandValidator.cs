using FluentValidation;

namespace Entitlements.Application.Commands.Editions.RemoveEditionFeature;

/// <summary>
/// Validator for RemoveEditionFeatureCommand.
/// </summary>
public sealed class RemoveEditionFeatureCommandValidator : AbstractValidator<RemoveEditionFeatureCommand>
{
    public RemoveEditionFeatureCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty();
            RuleFor(v => v.FeatureId).NotEmpty();
    }
}
