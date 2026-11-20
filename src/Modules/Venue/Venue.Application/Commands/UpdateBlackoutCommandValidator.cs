using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for <see cref="UpdateBlackoutCommand"/>.
/// </summary>
public sealed class UpdateBlackoutCommandValidator : AbstractValidator<UpdateBlackoutCommand>
{
    /// <summary>
    /// Initializes validation rules for updating a blackout window.
    /// </summary>
    public UpdateBlackoutCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.TimeZoneId).NotEmpty();
        RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
        RuleFor(v => v.ExpectedVersion).GreaterThan(0);
        RuleFor(v => v.RowVersion).Must(rv => rv is null || rv.Length > 0);
    }
}
