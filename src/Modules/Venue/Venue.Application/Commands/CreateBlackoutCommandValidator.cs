using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateBlackoutCommandValidator.
/// </summary>
public sealed class CreateBlackoutCommandValidator : AbstractValidator<CreateBlackoutCommand>
{
    public CreateBlackoutCommandValidator()
    {
            RuleFor(v => v.ResourceId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TimeZoneId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.StartLocal).NotNull();
            RuleFor(v => v.EndLocal).NotNull();
            RuleFor(v => v.HardBlock).NotNull();
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
        }
}
