using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for UpdateOptionSetVersionCommandValidator.
/// </summary>
public sealed class UpdateOptionSetVersionCommandValidator : AbstractValidator<UpdateOptionSetVersionCommand>
{
    public UpdateOptionSetVersionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Items).NotNull();
            RuleFor(v => v.null).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
