using FluentValidation;
using Identity.Application.Services;

namespace Identity.Application.Commands.Account;

/// <summary>
/// FluentValidation rules for <see cref="SetAdminWorkspaceEntryCommand"/>.
/// </summary>
public sealed class SetAdminWorkspaceEntryCommandValidator
    : AbstractValidator<SetAdminWorkspaceEntryCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="SetAdminWorkspaceEntryCommand"/>.
    /// </summary>
    public SetAdminWorkspaceEntryCommandValidator()
    {
        RuleFor(x => x.WorkspaceKey).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Payload).NotNull();
        When(
            x => x.Payload is not null,
            () =>
            {
                RuleFor(x => x.Payload.Target)
                    .NotEmpty()
                    .MaximumLength(LandingTargetParser.MaxTokenLength)
                    .Must(t =>
                        LandingTargetParser.TryParse(t, out var parsed)
                        && parsed.Kind == LandingTargetKind.MenuItem
                    )
                    .WithMessage("Workspace start page must be a valid menu:<slug> target.");
            }
        );
    }
}
