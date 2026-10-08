using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for UpdateSiteCommandValidator.
/// </summary>
public sealed class UpdateSiteCommandValidator : AbstractValidator<UpdateSiteCommand>
{
    public UpdateSiteCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
