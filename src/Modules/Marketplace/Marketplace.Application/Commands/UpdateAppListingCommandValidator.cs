using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for UpdateAppListingCommandValidator.
/// </summary>
public sealed class UpdateAppListingCommandValidator : AbstractValidator<UpdateAppListingCommand>
{
    public UpdateAppListingCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Tagline).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IconUrl).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Version).NotEmpty().MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
