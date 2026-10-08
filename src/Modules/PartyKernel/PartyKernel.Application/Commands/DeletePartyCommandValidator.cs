using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for DeletePartyCommandValidator.
/// </summary>
public sealed class DeletePartyCommandValidator : AbstractValidator<DeletePartyCommand>
{
    public DeletePartyCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
