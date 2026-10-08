using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for DeletePartyPersonCommandValidator.
/// </summary>
public sealed class DeletePartyPersonCommandValidator : AbstractValidator<DeletePartyPersonCommand>
{
    public DeletePartyPersonCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
