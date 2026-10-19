using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for CreatePartyCommand.
/// </summary>
public sealed class CreatePartyCommandValidator : AbstractValidator<CreatePartyCommand>
{
    public CreatePartyCommandValidator()
    {
        RuleFor(v => v.Type).IsInEnum();
        RuleFor(v => v.DisplayName).NotEmpty().MaximumLength(200);
        RuleFor(v => v.IdempotencyKey).MaximumLength(200);
    }
}
