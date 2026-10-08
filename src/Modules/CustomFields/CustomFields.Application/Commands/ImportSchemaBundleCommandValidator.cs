using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for ImportSchemaBundleCommandValidator.
/// </summary>
public sealed class ImportSchemaBundleCommandValidator : AbstractValidator<ImportSchemaBundleCommand>
{
    public ImportSchemaBundleCommandValidator()
    {
            RuleFor(v => v.Bundle).NotNull();
        }
}
