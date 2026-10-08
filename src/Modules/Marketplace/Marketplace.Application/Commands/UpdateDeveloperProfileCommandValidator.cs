using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for UpdateDeveloperProfileCommandValidator.
/// </summary>
public sealed class UpdateDeveloperProfileCommandValidator : AbstractValidator<UpdateDeveloperProfileCommand>
{
    public UpdateDeveloperProfileCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.DeveloperName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Website).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SupportEmail).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Bio).NotEmpty().MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
