using FluentValidation;

namespace Venue.Application.Commands;

/// <summary>
/// Validator for UpdateSchedulableResourceCommandValidator.
/// </summary>
public sealed class UpdateSchedulableResourceCommandValidator : AbstractValidator<UpdateSchedulableResourceCommand>
{
    public UpdateSchedulableResourceCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.ParentSchedulableResourceId).MaximumLength(200);
            RuleFor(v => v.IsComposite).NotNull();
            RuleFor(v => v.NamedUnitLabel).MaximumLength(200);
            RuleFor(v => v.UnitCount).NotEmpty();
            RuleFor(v => v.AllocationMode).NotNull();
            RuleFor(v => v.MaxConcurrentUsage).NotEmpty();
            RuleFor(v => v.null).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
