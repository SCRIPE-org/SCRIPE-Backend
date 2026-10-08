using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for UpdateContactPointCommandValidator.
/// </summary>
public sealed class UpdateContactPointCommandValidator : AbstractValidator<UpdateContactPointCommand>
{
    public UpdateContactPointCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.PartyId).NotEmpty();
            RuleFor(v => v.Type).NotNull();
            RuleFor(v => v.Value).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsPrimary).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
