using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for UpdateFacilityResourceProfileCommandValidator.
/// </summary>
public sealed class UpdateFacilityResourceProfileCommandValidator : AbstractValidator<UpdateFacilityResourceProfileCommand>
{
    public UpdateFacilityResourceProfileCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.ResourceKindCode).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TimeZoneId).MaximumLength(200);
            RuleFor(v => v.Days).NotNull();
            RuleFor(v => v.SetupBufferMinutes).NotEmpty();
            RuleFor(v => v.CleanupBufferMinutes).NotEmpty();
            RuleFor(v => v.UsageTypes).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
