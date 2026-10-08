using FluentValidation;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Validator for RemoveTenantDomainCommandValidator.
/// </summary>
public sealed class RemoveTenantDomainCommandValidator : AbstractValidator<RemoveTenantDomainCommand>
{
    public RemoveTenantDomainCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DomainId).NotEmpty().MaximumLength(200);
        }
}
