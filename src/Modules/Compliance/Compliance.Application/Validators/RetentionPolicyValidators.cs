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
