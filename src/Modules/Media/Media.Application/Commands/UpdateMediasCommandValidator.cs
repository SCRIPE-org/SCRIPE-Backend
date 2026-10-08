using FluentValidation;

namespace Media.Application.Commands;

/// <summary>
/// Validator for UpdateMediasCommandValidator.
/// </summary>
public sealed class UpdateMediasCommandValidator : AbstractValidator<UpdateMediasCommand>
{
    public UpdateMediasCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.IsActive).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
