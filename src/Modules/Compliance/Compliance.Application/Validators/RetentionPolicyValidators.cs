using Compliance.Application.Commands.Consent;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Commands.Regulations;
using Compliance.Application.Commands.Reports;
using Compliance.Application.Commands.Retention;
using Compliance.Domain.Enums;
using FluentValidation;

namespace Compliance.Application.Validators;

/// <summary>
/// Defines utility methods and parameters for the Create Retention Policy Command Validator component within the identity, billing, or system layers.
/// </summary>
public class CreateRetentionPolicyCommandValidator : AbstractValidator<CreateRetentionPolicyCommand>
{
    public CreateRetentionPolicyCommandValidator()
    {
            RuleFor(v => v.Category).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.RetentionDays).NotEmpty();
            RuleFor(v => v.ExpiryAction).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsActive).NotNull();
        }.");

        RuleFor(x => x.RetentionDays)
            .GreaterThan(0).WithMessage("Retention days must be a positive number.")
            .LessThanOrEqualTo(36500).WithMessage("Retention period cannot exceed 100 years (36500 days).");

        RuleFor(x => x.ExpiryAction)
            .NotEmpty().WithMessage("Expiry action is required.")
            .MaximumLength(50).WithMessage("Expiry action must not exceed 50 characters.");
    }
}

/// <summary>
/// Defines utility methods and parameters for the Update Retention Policy Command Validator component within the identity, billing, or system layers.
/// </summary>
public class UpdateRetentionPolicyCommandValidator : AbstractValidator<UpdateRetentionPolicyCommand>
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
