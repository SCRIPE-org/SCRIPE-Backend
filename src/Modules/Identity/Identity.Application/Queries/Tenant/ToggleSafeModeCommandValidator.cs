using FluentValidation;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Validator for ToggleSafeModeCommandValidator.
/// </summary>
public sealed class ToggleSafeModeCommandValidator : AbstractValidator<ToggleSafeModeCommand>
{
    public ToggleSafeModeCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Enable).NotNull();
        }
}
