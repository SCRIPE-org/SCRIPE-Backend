using FluentValidation;

namespace Hrms.Application.Commands;

/// <summary>
/// Validator for UpdateCertificationCommandValidator.
/// </summary>
public sealed class UpdateCertificationCommandValidator : AbstractValidator<UpdateCertificationCommand>
{
    public UpdateCertificationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.StaffMemberId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Issuer).MaximumLength(200);
            RuleFor(v => v.IssuedOn).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
