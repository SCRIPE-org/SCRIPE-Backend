using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for BackfillFieldGroupStableKeysCommandValidator.
/// </summary>
public sealed class BackfillFieldGroupStableKeysCommandValidator : AbstractValidator<BackfillFieldGroupStableKeysCommand>
{
    public BackfillFieldGroupStableKeysCommandValidator()
    {
        // No properties to validate
    }
}
