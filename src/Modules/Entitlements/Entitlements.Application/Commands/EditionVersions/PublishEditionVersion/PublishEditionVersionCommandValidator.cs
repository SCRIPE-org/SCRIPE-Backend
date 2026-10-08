using FluentValidation;

namespace Entitlements.Application.Commands.EditionVersions.PublishEditionVersion;

/// <summary>
/// Validator for PublishEditionVersionCommandValidator.
/// </summary>
public sealed class PublishEditionVersionCommandValidator : AbstractValidator<PublishEditionVersionCommand>
{
    public PublishEditionVersionCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.VersionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RolloutStrategy).NotEmpty().MaximumLength(200);
        }
}
