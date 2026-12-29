using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for UpdateApiKeyCommand.
/// </summary>
public sealed class UpdateApiKeyCommandValidator : AbstractValidator<UpdateApiKeyCommand>
{
    public UpdateApiKeyCommandValidator()
    {
        RuleFor(v => v.KeyId).NotEmpty();
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.Name).MaximumLength(100).When(v => v.Name != null);
        RuleFor(v => v.Description).MaximumLength(500).When(v => v.Description != null);
        RuleFor(v => v.Scopes).MaximumLength(200).When(v => v.Scopes != null);
        RuleFor(v => v.RateLimitPerMinute).GreaterThanOrEqualTo(0);
        RuleFor(v => v.MonthlyQuota).GreaterThanOrEqualTo(0);
        RuleFor(v => v.BurstAllowancePercent).GreaterThanOrEqualTo(0);
        RuleFor(v => v.QuotaResetDay).InclusiveBetween(1, 28);
        RuleFor(v => v.AlertThresholdPercent).InclusiveBetween(0, 100);
        RuleFor(v => v.IpWhitelist)
            .Cascade(CascadeMode.Stop)
            .MaximumLength(200)
            .Must(ApiKeyAddressList.IsValid)
            .WithMessage(ApiKeyAddressList.InvalidMessage);
        RuleFor(v => v.ChangedByUserId).NotEmpty();
        RuleFor(v => v.ChangedByUserName).NotEmpty().MaximumLength(200);
    }
}
