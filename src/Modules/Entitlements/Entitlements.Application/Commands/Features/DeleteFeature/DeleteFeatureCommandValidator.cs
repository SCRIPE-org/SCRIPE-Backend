using FluentValidation;

namespace Entitlements.Application.Commands.Features.DeleteFeature;

/// <summary>
/// Validator for DeleteFeatureCommand.
/// </summary>
public sealed class DeleteFeatureCommandValidator : AbstractValidator<DeleteFeatureCommand>
{
    public DeleteFeatureCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
