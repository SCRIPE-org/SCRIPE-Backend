using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for UpdateSchedulableResourceCommand.
/// </summary>
public sealed class UpdateSchedulableResourceCommandValidator
    : AbstractValidator<UpdateSchedulableResourceCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="UpdateSchedulableResourceCommand"/>.
    /// </summary>
    public UpdateSchedulableResourceCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
        RuleFor(v => v.NamedUnitLabel).MaximumLength(200).When(v => v.NamedUnitLabel != null);
    }
}
