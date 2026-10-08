using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for DeleteSchedulableResourceCommandValidator.
/// </summary>
public sealed class DeleteSchedulableResourceCommandValidator : AbstractValidator<DeleteSchedulableResourceCommand>
{
    public DeleteSchedulableResourceCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
