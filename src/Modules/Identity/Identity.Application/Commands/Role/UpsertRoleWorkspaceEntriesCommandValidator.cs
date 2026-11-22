using FluentValidation;
using Identity.Application.Services;

namespace Identity.Application.Commands.Role;

/// <summary>
/// FluentValidation rules for <see cref="UpsertRoleWorkspaceEntriesCommand"/>.
/// </summary>
public sealed class UpsertRoleWorkspaceEntriesCommandValidator
    : AbstractValidator<UpsertRoleWorkspaceEntriesCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="UpsertRoleWorkspaceEntriesCommand"/>.
    /// </summary>
    public UpsertRoleWorkspaceEntriesCommandValidator()
    {
        RuleFor(x => x.RoleId).NotEmpty();
        RuleFor(x => x.Policies)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(policies => policies is not null && policies.All(p => p is not null))
            .WithMessage("Role workspace entry rule items cannot be null.")
            .Must(policies =>
                policies!
                    .Select(p => p.WorkspaceKey?.Trim())
                    .Where(k => !string.IsNullOrWhiteSpace(k))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Count() == policies!.Count
            )
            .WithMessage("Duplicate workspace keys are not allowed in role workspace entry rules.");

        When(
            x => x.Policies is not null && x.Policies.All(p => p is not null),
            () =>
            {
                RuleForEach(x => x.Policies)
                    .Where(p => p is not null)
                    .ChildRules(item =>
                    {
                        item.RuleFor(p => p.WorkspaceKey).NotEmpty().MaximumLength(50);
                        item.RuleFor(p => p.Target)
                            .NotEmpty()
                            .MaximumLength(LandingTargetParser.MaxTokenLength)
                            .Must(t =>
                                LandingTargetParser.TryParse(t, out var parsed)
                                && parsed.Kind == LandingTargetKind.MenuItem
                            )
                            .WithMessage(
                                "Role workspace start page must be a valid menu:<slug> target."
                            );
                    });
            }
        );
    }
}
