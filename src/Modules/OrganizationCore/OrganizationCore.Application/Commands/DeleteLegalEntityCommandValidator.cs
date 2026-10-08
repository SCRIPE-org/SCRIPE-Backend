using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for DeleteLegalEntityCommand.
/// </summary>
public sealed class DeleteLegalEntityCommandValidator : AbstractValidator<DeleteLegalEntityCommand>
{
    public DeleteLegalEntityCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
