using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for UpdateBlackoutCommandValidator.
/// </summary>
public sealed class UpdateBlackoutCommandValidator : AbstractValidator<UpdateBlackoutCommand>
{
    public UpdateBlackoutCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TimeZoneId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.StartLocal).NotNull();
            RuleFor(v => v.EndLocal).NotNull();
            RuleFor(v => v.HardBlock).NotNull();
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ExpectedVersion).NotEmpty();
            RuleFor(v => v.default!).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
