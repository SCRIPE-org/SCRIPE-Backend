using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateBlackoutCommand.
/// </summary>
public sealed class CreateBlackoutCommandValidator : AbstractValidator<CreateBlackoutCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="CreateBlackoutCommand"/>.
    /// </summary>
    public CreateBlackoutCommandValidator()
    {
        RuleFor(v => v.ResourceId).NotEmpty();
        RuleFor(v => v.TimeZoneId).NotEmpty();
        RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
    }
}
