using FluentValidation;

namespace Entitlements.Application.Commands.EditionVersions.CancelEditionVersion;

/// <summary>
/// Validator for CancelEditionVersionCommand.
/// </summary>
public sealed class CancelEditionVersionCommandValidator : AbstractValidator<CancelEditionVersionCommand>
{
    public CancelEditionVersionCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty();
            RuleFor(v => v.VersionId).NotEmpty();
    }
}
