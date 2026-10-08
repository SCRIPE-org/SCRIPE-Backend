using FluentValidation;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Validator for CreateRetentionPolicyCommandValidator.
/// </summary>
public sealed class CreateRetentionPolicyCommandValidator : AbstractValidator<CreateRetentionPolicyCommand>
{
    public CreateRetentionPolicyCommandValidator()
    {
            RuleFor(v => v.Category).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.RetentionDays).NotEmpty();
            RuleFor(v => v.ExpiryAction).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsActive).NotNull();
        }
}
