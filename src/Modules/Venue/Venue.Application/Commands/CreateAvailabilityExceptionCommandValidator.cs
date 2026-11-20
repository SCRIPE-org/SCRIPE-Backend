using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateAvailabilityExceptionCommand.
/// </summary>
public sealed class CreateAvailabilityExceptionCommandValidator
    : AbstractValidator<CreateAvailabilityExceptionCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="CreateAvailabilityExceptionCommand"/>.
    /// </summary>
    public CreateAvailabilityExceptionCommandValidator()
    {
        RuleFor(v => v.ResourceId).NotEmpty();
        RuleFor(v => v.TimeZoneId).NotEmpty();
        RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
    }
}
