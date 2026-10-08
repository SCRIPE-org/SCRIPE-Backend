using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for DeleteLegalEntityCommandValidator.
/// </summary>
public sealed class DeleteLegalEntityCommandValidator : AbstractValidator<DeleteLegalEntityCommand>
{
    public DeleteLegalEntityCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
