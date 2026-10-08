using FluentValidation;

namespace Entitlements.Application.Commands.EditionVersions.PublishEditionVersion;

/// <summary>
/// Validator for PublishEditionVersionCommand.
/// </summary>
public sealed class PublishEditionVersionCommandValidator : AbstractValidator<PublishEditionVersionCommand>
{
    public PublishEditionVersionCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty();
            RuleFor(v => v.VersionId).NotEmpty();
            RuleFor(v => v.RolloutStrategy).NotEmpty().MaximumLength(200);
    }
}
