using FluentValidation;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Validator for UpdateTenantDomainCommand.
/// </summary>
public sealed class UpdateTenantDomainCommandValidator
    : AbstractValidator<UpdateTenantDomainCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateTenantDomainCommandValidator"/> class.
    /// </summary>
    public UpdateTenantDomainCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.DomainId).NotEmpty();
        RuleFor(v => v.RowVersion).NotNull();
        RuleFor(v => v.RedirectTo).MaximumLength(200).When(v => v.RedirectTo != null);
    }
}
