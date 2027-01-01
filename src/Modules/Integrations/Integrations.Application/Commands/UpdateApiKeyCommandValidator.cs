using FluentValidation;
using Integrations.Domain.Services;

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
        RuleFor(v => v.UseCase)
            .MaximumLength(50)
            .Must(v => ApiKeyMetadataAllowlist.IsValidUseCase(ApiKeyMetadataAllowlist.NormalizeOptional(v)))
            .WithMessage("Unsupported API key use case.")
            .When(v => v.UseCase != null);
        RuleFor(v => v.IconKey)
            .MaximumLength(50)
            .Must(v => ApiKeyMetadataAllowlist.IsValidIconKey(ApiKeyMetadataAllowlist.NormalizeOptional(v)))
            .WithMessage("Unsupported API key icon key.")
            .When(v => v.IconKey != null);
        RuleFor(v => v.IconColor)
            .MaximumLength(32)
            .Must(v => ApiKeyMetadataAllowlist.IsValidIconColor(ApiKeyMetadataAllowlist.NormalizeOptional(v)))
            .WithMessage("Unsupported API key icon color.")
            .When(v => v.IconColor != null);
        RuleFor(v => v.AllowedOrigins)
            .MaximumLength(ApiKeyAllowedOrigins.MaxStoredLength)
            .When(v => v.AllowedOrigins != null);
        RuleFor(v => v)
            .Must(v => !(v.ExpiresAt.HasValue && v.ClearExpiration))
            .WithErrorCode("ApiKey.ConflictingExpiration")
            .WithMessage("Cannot specify both ExpiresAt and ClearExpiration.");
        RuleFor(v => v.ExpiresAt)
            .Cascade(CascadeMode.Stop)
            .Must(v => v!.Value.Kind != DateTimeKind.Unspecified)
            .WithErrorCode("ApiKey.InvalidExpiration")
            .WithMessage("Expiration timestamp must include an explicit UTC offset.")
            .Must(v =>
            {
                var utc = v!.Value.ToUniversalTime();
                return utc > DateTime.UtcNow && utc < DateTime.MaxValue.Date;
            })
            .WithErrorCode("ApiKey.InvalidExpiration")
            .WithMessage("Expiration date must be a valid future UTC timestamp.")
            .When(v => v.ExpiresAt.HasValue);
        RuleFor(v => v.ChangedByUserId).NotEmpty();
        RuleFor(v => v.ChangedByUserName).NotEmpty().MaximumLength(200);
    }
}
