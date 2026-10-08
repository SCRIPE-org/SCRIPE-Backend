using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for UpdateDeveloperProfileCommand.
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
    }
}
