using FluentValidation;

namespace Analytics.Application.Commands.Events;

/// <summary>
/// Validator for TrackEventCommand.
/// </summary>
public sealed class TrackEventCommandValidator : AbstractValidator<TrackEventCommand>
{
    public TrackEventCommandValidator()
    {
            RuleFor(v => v.EventName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.MetadataJson).MaximumLength(200).When(v => v.MetadataJson != null);
    }
}
