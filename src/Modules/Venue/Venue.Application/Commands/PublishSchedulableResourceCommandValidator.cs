using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for PublishSchedulableResourceCommandValidator.
/// </summary>
public sealed class PublishSchedulableResourceCommandValidator : AbstractValidator<PublishSchedulableResourceCommand>
{
    public PublishSchedulableResourceCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
