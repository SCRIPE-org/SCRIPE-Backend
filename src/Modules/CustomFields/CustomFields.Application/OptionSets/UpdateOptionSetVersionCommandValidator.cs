using FluentValidation;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Validator for UpdateOptionSetVersionCommand.
/// </summary>
public sealed class UpdateOptionSetVersionCommandValidator : AbstractValidator<UpdateOptionSetVersionCommand>
{
    public UpdateOptionSetVersionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Items).NotNull();
    }
}
