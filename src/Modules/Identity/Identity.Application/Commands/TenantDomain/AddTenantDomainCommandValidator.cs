using FluentValidation;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Validator for AddTenantDomainCommand.
/// </summary>
public sealed class AddTenantDomainCommandValidator : AbstractValidator<AddTenantDomainCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AddTenantDomainCommandValidator"/> class.
    /// </summary>
    public AddTenantDomainCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.Domain).NotEmpty().MaximumLength(200);
        RuleFor(v => v.RedirectTo).MaximumLength(200).When(v => v.RedirectTo != null);
    }
}
