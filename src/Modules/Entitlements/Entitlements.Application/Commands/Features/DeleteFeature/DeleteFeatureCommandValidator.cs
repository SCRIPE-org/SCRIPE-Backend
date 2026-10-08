using FluentValidation;

namespace Entitlements.Application.Commands.Features.DeleteFeature;

/// <summary>
/// Validator for DeleteFeatureCommandValidator.
/// </summary>
public sealed class DeleteFeatureCommandValidator : AbstractValidator<DeleteFeatureCommand>
{
    public DeleteFeatureCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
