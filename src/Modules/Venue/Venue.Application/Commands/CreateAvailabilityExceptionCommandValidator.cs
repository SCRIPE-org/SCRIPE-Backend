using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateAvailabilityExceptionCommandValidator.
/// </summary>
public sealed class CreateAvailabilityExceptionCommandValidator : AbstractValidator<CreateAvailabilityExceptionCommand>
{
    public CreateAvailabilityExceptionCommandValidator()
    {
            RuleFor(v => v.ResourceId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TimeZoneId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.StartLocal).NotNull();
            RuleFor(v => v.EndLocal).NotNull();
            RuleFor(v => v.Mode).NotNull();
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Priority).NotEmpty();
        }
}
