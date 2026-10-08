using FluentValidation;

namespace Entitlements.Application.Commands.EditionVersions.CancelEditionVersion;

/// <summary>
/// Validator for CancelEditionVersionCommandValidator.
/// </summary>
public sealed class CancelEditionVersionCommandValidator : AbstractValidator<CancelEditionVersionCommand>
{
    public CancelEditionVersionCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.VersionId).NotEmpty().MaximumLength(200);
        }
}
