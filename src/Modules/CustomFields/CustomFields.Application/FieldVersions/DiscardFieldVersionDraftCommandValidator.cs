using FluentValidation;

namespace CustomFields.Application.FieldVersions;

/// <summary>
/// Validator for DiscardFieldVersionDraftCommand.
/// </summary>
public sealed class DiscardFieldVersionDraftCommandValidator : AbstractValidator<DiscardFieldVersionDraftCommand>
{
    public DiscardFieldVersionDraftCommandValidator()
    {
            RuleFor(v => v.FieldId).NotEmpty();
    }
}
