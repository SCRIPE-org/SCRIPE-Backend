using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for VerifyMagicLinkLoginCommand.
/// </summary>
public sealed class VerifyMagicLinkLoginCommandValidator
    : AbstractValidator<VerifyMagicLinkLoginCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyMagicLinkLoginCommandValidator"/> class.
    /// </summary>
    public VerifyMagicLinkLoginCommandValidator()
    {
        RuleFor(v => v.Token).NotEmpty().MaximumLength(200);
        RuleFor(v => v.TenantId).MaximumLength(200).When(v => v.TenantId != null);
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
