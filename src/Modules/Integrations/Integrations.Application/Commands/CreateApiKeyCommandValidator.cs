using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for CreateApiKeyCommand.
/// </summary>
public sealed class CreateApiKeyCommandValidator : AbstractValidator<CreateApiKeyCommand>
{
    public CreateApiKeyCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.Name).NotEmpty().MaximumLength(100);
        RuleFor(v => v.Scopes).NotEmpty().MaximumLength(200);
        RuleFor(v => v.ExpiryDays)
            .Must(days => CreateApiKeyCommand.TryResolveExpiry(days, DateTime.UtcNow, out _))
            .WithMessage(CreateApiKeyCommand.InvalidExpiryMessage);
        RuleFor(v => v.Description).MaximumLength(500).When(v => v.Description != null);
        RuleFor(v => v.RateLimitPerMinute).GreaterThanOrEqualTo(0);
        RuleFor(v => v.MonthlyQuota).GreaterThanOrEqualTo(0);
        RuleFor(v => v.IpWhitelist)
            .Cascade(CascadeMode.Stop)
            .MaximumLength(200)
            .Must(ApiKeyAddressList.IsValid)
            .WithMessage(ApiKeyAddressList.InvalidMessage);
    }
}
