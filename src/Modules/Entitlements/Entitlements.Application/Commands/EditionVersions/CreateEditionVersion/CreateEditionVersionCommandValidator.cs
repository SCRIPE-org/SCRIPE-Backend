using FluentValidation;

namespace Entitlements.Application.Commands.EditionVersions.CreateEditionVersion;

/// <summary>
/// Validator for CreateEditionVersionCommandValidator.
/// </summary>
public sealed class CreateEditionVersionCommandValidator : AbstractValidator<CreateEditionVersionCommand>
{
    public CreateEditionVersionCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ChangeNotes).MaximumLength(200);
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
        }
}
