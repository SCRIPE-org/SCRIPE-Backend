using Core.Application.Idempotency;
using FluentValidation;
using Identity.Application.Services;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validator for <see cref="PatchAccountRecordDisplayPreferencesCommand"/>.
/// Enforces S05 Amendment A presentation mode capability bounds and stable registry key syntax.
/// </summary>
public sealed class PatchAccountRecordDisplayPreferencesCommandValidator
    : AbstractValidator<PatchAccountRecordDisplayPreferencesCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="PatchAccountRecordDisplayPreferencesCommand"/>.
    /// </summary>
    public PatchAccountRecordDisplayPreferencesCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();

        When(
            v => v.Payload != null,
            () =>
            {
                RuleFor(v => v.Payload!)
                    .Must(p =>
                        p.ResetGlobal
                        || !string.IsNullOrWhiteSpace(p.GlobalViewMode)
                        || !string.IsNullOrWhiteSpace(p.GlobalEditMode)
                        || !string.IsNullOrWhiteSpace(p.RegistryKey)
                    )
                    .WithMessage(
                        "Patch must specify a global record display change, reset, or target registryKey."
                    );

                RuleFor(v => v.Payload!.GlobalViewMode!)
                    .Must(RecordDisplayPreferencesHelper.IsValidViewMode)
                    .WithMessage(
                        "Invalid global view mode. Allowed values: adaptive, full_page, side_sheet, split_view, expanded_row."
                    )
                    .When(v => !string.IsNullOrWhiteSpace(v.Payload!.GlobalViewMode));

                RuleFor(v => v.Payload!.GlobalEditMode!)
                    .Must(RecordDisplayPreferencesHelper.IsValidEditMode)
                    .WithMessage(
                        "Invalid global edit mode. Allowed values: adaptive, full_page, side_sheet, dialog."
                    )
                    .When(v => !string.IsNullOrWhiteSpace(v.Payload!.GlobalEditMode));

                RuleFor(v => v.Payload!.RegistryKey!)
                    .Must(RecordDisplayPreferencesHelper.IsValidRegistryKey)
                    .WithMessage("Invalid registry key format.")
                    .When(v => !string.IsNullOrWhiteSpace(v.Payload!.RegistryKey));

                RuleFor(v => v.Payload!)
                    .Must(p => !string.IsNullOrWhiteSpace(p.RegistryKey))
                    .WithMessage(
                        "registryKey is required when resetting or updating registry record display overrides."
                    )
                    .When(v =>
                        v.Payload!.ResetRegistryOverride
                        || v.Payload!.RegistryViewMode is not null
                        || v.Payload!.RegistryEditMode is not null
                    );

                RuleFor(v => v.Payload!.RegistryViewMode!)
                    .Must(RecordDisplayPreferencesHelper.IsValidRegistryViewMode)
                    .WithMessage(
                        "Invalid registry view mode. Allowed values: adaptive, full_page, side_sheet, split_view, expanded_row, inherit."
                    )
                    .When(v => !string.IsNullOrWhiteSpace(v.Payload!.RegistryViewMode));

                RuleFor(v => v.Payload!.RegistryEditMode!)
                    .Must(RecordDisplayPreferencesHelper.IsValidRegistryEditMode)
                    .WithMessage(
                        "Invalid registry edit mode. Allowed values: adaptive, full_page, side_sheet, dialog, inherit."
                    )
                    .When(v => !string.IsNullOrWhiteSpace(v.Payload!.RegistryEditMode));
            }
        );
    }
}
