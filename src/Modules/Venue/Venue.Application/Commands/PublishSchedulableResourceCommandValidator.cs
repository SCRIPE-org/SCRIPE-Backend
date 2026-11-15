using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for PublishSchedulableResourceCommand.
/// </summary>
public sealed class PublishSchedulableResourceCommandValidator
    : AbstractValidator<PublishSchedulableResourceCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="PublishSchedulableResourceCommand"/>.
    /// </summary>
    public PublishSchedulableResourceCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
