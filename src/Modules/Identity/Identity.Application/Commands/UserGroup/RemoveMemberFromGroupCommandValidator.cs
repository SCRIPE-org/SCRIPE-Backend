using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for RemoveMemberFromGroupCommandValidator.
/// </summary>
public sealed class RemoveMemberFromGroupCommandValidator : AbstractValidator<RemoveMemberFromGroupCommand>
{
    public RemoveMemberFromGroupCommandValidator()
    {
            RuleFor(v => v.GroupId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.AdminId).NotEmpty().MaximumLength(200);
        }
}
