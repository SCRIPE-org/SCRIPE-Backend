using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for UpdatePartyRoleCommandValidator.
/// </summary>
public sealed class UpdatePartyRoleCommandValidator : AbstractValidator<UpdatePartyRoleCommand>
{
    public UpdatePartyRoleCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.PartyId).NotEmpty();
            RuleFor(v => v.RoleType).NotNull();
            RuleFor(v => v.ValidFrom).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
