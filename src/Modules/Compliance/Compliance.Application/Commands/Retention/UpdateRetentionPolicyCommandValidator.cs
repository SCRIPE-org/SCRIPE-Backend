using FluentValidation;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Validator for UpdateRetentionPolicyCommandValidator.
/// </summary>
public sealed class UpdateRetentionPolicyCommandValidator : AbstractValidator<UpdateRetentionPolicyCommand>
{
    public UpdateRetentionPolicyCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.PolicyId).NotEmpty();
            RuleFor(v => v.RetentionDays).NotEmpty();
            RuleFor(v => v.ExpiryAction).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsActive).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
