using FluentValidation;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Validator for UpdateRetentionPolicyCommand.
/// </summary>
public sealed class UpdateRetentionPolicyCommandValidator : AbstractValidator<UpdateRetentionPolicyCommand>
{
    public UpdateRetentionPolicyCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.PolicyId).NotEmpty();
            RuleFor(v => v.ExpiryAction).NotEmpty().MaximumLength(200);
    }
}
