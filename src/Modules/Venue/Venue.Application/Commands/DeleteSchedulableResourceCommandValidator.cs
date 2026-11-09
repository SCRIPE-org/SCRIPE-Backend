using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteSchedulableResourceCommand.
/// </summary>
public sealed class DeleteSchedulableResourceCommandValidator
    : AbstractValidator<DeleteSchedulableResourceCommand>
{
    public DeleteSchedulableResourceCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
