using FluentValidation;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Validator for SetPrimaryDomainCommand.
/// </summary>
public sealed class SetPrimaryDomainCommandValidator : AbstractValidator<SetPrimaryDomainCommand>
{
    public SetPrimaryDomainCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.DomainId).NotEmpty();
    }
}
