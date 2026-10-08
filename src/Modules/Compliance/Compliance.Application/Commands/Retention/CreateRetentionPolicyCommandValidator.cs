using FluentValidation;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Validator for CreateRetentionPolicyCommand.
/// </summary>
public sealed class CreateRetentionPolicyCommandValidator : AbstractValidator<CreateRetentionPolicyCommand>
{
    public CreateRetentionPolicyCommandValidator()
    {
            RuleFor(v => v.Category).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.ExpiryAction).NotEmpty().MaximumLength(200);
    }
}
