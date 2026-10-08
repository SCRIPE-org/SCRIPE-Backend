using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for CreateCertificationCommand.
/// </summary>
public sealed class CreateCertificationCommandValidator : AbstractValidator<CreateCertificationCommand>
{
    public CreateCertificationCommandValidator()
    {
            RuleFor(v => v.StaffMemberId).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Issuer).MaximumLength(200).When(v => v.Issuer != null);
    }
}
