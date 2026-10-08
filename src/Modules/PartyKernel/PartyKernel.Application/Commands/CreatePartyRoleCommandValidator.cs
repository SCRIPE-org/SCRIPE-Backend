using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for CreatePartyRoleCommandValidator.
/// </summary>
public sealed class CreatePartyRoleCommandValidator : AbstractValidator<CreatePartyRoleCommand>
{
    public CreatePartyRoleCommandValidator()
    {
            RuleFor(v => v.PartyId).NotEmpty();
            RuleFor(v => v.RoleType).NotNull();
            RuleFor(v => v.ValidFrom).NotNull();
        }
}
