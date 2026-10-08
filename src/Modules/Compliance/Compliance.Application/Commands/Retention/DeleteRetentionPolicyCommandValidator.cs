using FluentValidation;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Validator for DeleteRetentionPolicyCommandValidator.
/// </summary>
public sealed class DeleteRetentionPolicyCommandValidator : AbstractValidator<DeleteRetentionPolicyCommand>
{
    public DeleteRetentionPolicyCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.PolicyId).NotEmpty();
        }
}
