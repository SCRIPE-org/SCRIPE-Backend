using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteSchedulableResourceCommand.
/// </summary>
public sealed class DeleteSchedulableResourceCommandValidator
    : AbstractValidator<DeleteSchedulableResourceCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="DeleteSchedulableResourceCommand"/>.
    /// </summary>
    public DeleteSchedulableResourceCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
