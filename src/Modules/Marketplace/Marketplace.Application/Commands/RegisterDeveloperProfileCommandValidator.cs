using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for RegisterDeveloperProfileCommandValidator.
/// </summary>
public sealed class RegisterDeveloperProfileCommandValidator : AbstractValidator<RegisterDeveloperProfileCommand>
{
    public RegisterDeveloperProfileCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.DeveloperName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Website).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SupportEmail).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Bio).NotEmpty().MaximumLength(200);
        }
}
