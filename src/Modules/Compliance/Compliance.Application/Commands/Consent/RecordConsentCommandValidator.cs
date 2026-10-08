using FluentValidation;

namespace Compliance.Application.Commands.Consent;

/// <summary>
/// Validator for RecordConsentCommandValidator.
/// </summary>
public sealed class RecordConsentCommandValidator : AbstractValidator<RecordConsentCommand>
{
    public RecordConsentCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.SubjectType).NotNull();
            RuleFor(v => v.SubjectId).NotEmpty();
            RuleFor(v => v.PurposeId).NotEmpty();
            RuleFor(v => v.Action).NotNull();
            RuleFor(v => v.ConsentVersion).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IpAddress).MaximumLength(200);
            RuleFor(v => v.UserAgent).MaximumLength(200);
            RuleFor(v => v.CollectionMethod).NotEmpty().MaximumLength(200);
        }
}
