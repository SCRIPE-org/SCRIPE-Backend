using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for <see cref="DeleteBlackoutCommand"/>.
/// </summary>
public sealed class DeleteBlackoutCommandValidator : AbstractValidator<DeleteBlackoutCommand>
{
    /// <summary>
    /// Initializes validation rules for deleting a blackout window.
    /// </summary>
    public DeleteBlackoutCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.ExpectedVersion).GreaterThan(0);
        RuleFor(v => v.RowVersion).Must(rv => rv is null || rv.Length > 0);
    }
}
