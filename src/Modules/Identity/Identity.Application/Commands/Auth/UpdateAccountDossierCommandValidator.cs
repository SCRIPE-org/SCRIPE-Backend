using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for UpdateAccountDossierCommand.
/// </summary>
public sealed class UpdateAccountDossierCommandValidator
    : AbstractValidator<UpdateAccountDossierCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateAccountDossierCommandValidator"/> class.
    /// </summary>
    public UpdateAccountDossierCommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.FirstName).MaximumLength(200).When(v => v.FirstName != null);
        RuleFor(v => v.LastName).MaximumLength(200).When(v => v.LastName != null);
        RuleFor(v => v.PhoneNumber).MaximumLength(200).When(v => v.PhoneNumber != null);
        RuleFor(v => v.AdminSettingsJson)
            .MaximumLength(10000)
            .When(v => v.AdminSettingsJson != null);
    }
}
