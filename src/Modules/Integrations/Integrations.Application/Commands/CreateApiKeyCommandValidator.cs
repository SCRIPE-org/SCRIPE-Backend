using FluentValidation;
using Integrations.Domain.Services;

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
        RuleFor(v => v.Environment)
            .IsInEnum()
            .WithMessage("Environment must be Production, Staging, or Development.");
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
            .Cascade(CascadeMode.Stop)
            .MaximumLength(ApiKeyAllowedOrigins.MaxStoredLength)
            .Must((cmd, origins) => ApiKeyAllowedOrigins.TryNormalize(origins, cmd.Environment, out _, out _))
            .WithMessage(ApiKeyAllowedOrigins.InvalidMessage)
            .When(v => v.AllowedOrigins != null);
    }
}
