using FluentValidation;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Validator for SetPrimaryDomainCommandValidator.
/// </summary>
public sealed class SetPrimaryDomainCommandValidator : AbstractValidator<SetPrimaryDomainCommand>
{
    public SetPrimaryDomainCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DomainId).NotEmpty().MaximumLength(200);
        }
}
