using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for CreateFacilityResourceProfileCommandValidator.
/// </summary>
public sealed class CreateFacilityResourceProfileCommandValidator : AbstractValidator<CreateFacilityResourceProfileCommand>
{
    public CreateFacilityResourceProfileCommandValidator()
    {
            RuleFor(v => v.FacilityId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.ResourceKindCode).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TimeZoneId).MaximumLength(200);
            RuleFor(v => v.Days).NotNull();
            RuleFor(v => v.SetupBufferMinutes).NotEmpty();
            RuleFor(v => v.CleanupBufferMinutes).NotEmpty();
            RuleFor(v => v.UsageTypes).NotNull();
        }
}
