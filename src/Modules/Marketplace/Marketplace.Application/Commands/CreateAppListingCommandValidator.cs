using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for CreateAppListingCommandValidator.
/// </summary>
public sealed class CreateAppListingCommandValidator : AbstractValidator<CreateAppListingCommand>
{
    public CreateAppListingCommandValidator()
    {
            RuleFor(v => v.PluginId).NotEmpty();
            RuleFor(v => v.DeveloperProfileId).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Tagline).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IconUrl).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Version).NotEmpty().MaximumLength(200);
        }
}
