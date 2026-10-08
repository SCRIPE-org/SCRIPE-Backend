using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for PublishSchedulableResourceCommand.
/// </summary>
public sealed class PublishSchedulableResourceCommandValidator : AbstractValidator<PublishSchedulableResourceCommand>
{
    public PublishSchedulableResourceCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
