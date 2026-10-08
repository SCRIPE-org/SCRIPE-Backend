using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for CreatePartyCommandValidator.
/// </summary>
public sealed class CreatePartyCommandValidator : AbstractValidator<CreatePartyCommand>
{
    public CreatePartyCommandValidator()
    {
            RuleFor(v => v.Type).NotNull();
            RuleFor(v => v.DisplayName).NotEmpty().MaximumLength(200);
        }
}
