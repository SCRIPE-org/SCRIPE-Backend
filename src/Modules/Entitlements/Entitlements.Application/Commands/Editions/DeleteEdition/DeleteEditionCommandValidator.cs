using FluentValidation;

namespace Entitlements.Application.Commands.Editions.DeleteEdition;

/// <summary>
/// Validator for DeleteEditionCommandValidator.
/// </summary>
public sealed class DeleteEditionCommandValidator : AbstractValidator<DeleteEditionCommand>
{
    public DeleteEditionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
