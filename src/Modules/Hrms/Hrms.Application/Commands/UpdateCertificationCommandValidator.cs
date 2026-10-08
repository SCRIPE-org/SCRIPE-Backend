using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for UpdateCertificationCommand.
/// </summary>
public sealed class UpdateCertificationCommandValidator : AbstractValidator<UpdateCertificationCommand>
{
    public UpdateCertificationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.StaffMemberId).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Issuer).MaximumLength(200).When(v => v.Issuer != null);
    }
}
