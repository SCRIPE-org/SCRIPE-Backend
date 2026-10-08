using FluentValidation;

namespace Analytics.Application.Commands.Events;

/// <summary>
/// Validator for TrackEventCommand.
/// </summary>
public class TrackEventCommandValidator : AbstractValidator<TrackEventCommand>
{
    /// <summary>
    /// Initializes a new instance of the TrackEventCommandValidator class.
    /// </summary>
    public TrackEventCommandValidator()
    {
            RuleFor(v => v.EventName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.UserId).MaximumLength(200);
            RuleFor(v => v.TenantId).MaximumLength(200);
            RuleFor(v => v.MetadataJson).MaximumLength(200);
        }
}
