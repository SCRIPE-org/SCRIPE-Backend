using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for StartClusterRewrapMigrationCommandValidator.
/// </summary>
public sealed class StartClusterRewrapMigrationCommandValidator : AbstractValidator<StartClusterRewrapMigrationCommand>
{
    public StartClusterRewrapMigrationCommandValidator()
    {
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.250).NotNull();
            RuleFor(v => v.20).NotNull();
        }
}
