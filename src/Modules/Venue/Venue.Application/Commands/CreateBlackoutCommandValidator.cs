using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateBlackoutCommand.
/// </summary>
public sealed class CreateBlackoutCommandValidator : AbstractValidator<CreateBlackoutCommand>
{
    public CreateBlackoutCommandValidator()
    {
            RuleFor(v => v.ResourceId).NotEmpty();
            RuleFor(v => v.TimeZoneId).NotEmpty();
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
    }
}
