using FluentValidation;

namespace Entitlements.Application.Commands.EditionVersions.CreateEditionVersion;

/// <summary>
/// Validator for CreateEditionVersionCommand.
/// </summary>
public sealed class CreateEditionVersionCommandValidator : AbstractValidator<CreateEditionVersionCommand>
{
    public CreateEditionVersionCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty();
            RuleFor(v => v.ChangeNotes).MaximumLength(2000).When(v => v.ChangeNotes != null);
            RuleFor(v => v.FeatureValues).NotEmpty().When(v => v.FeatureValues != null);
    }
}
