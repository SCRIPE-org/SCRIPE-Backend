// FILE-EXCEPTION: file length
using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>Validator for <see cref="UpsertAccountCredentialCommand"/>.</summary>
public sealed class UpsertAccountCredentialCommandValidator : AbstractValidator<UpsertAccountCredentialCommand>
{
    public UpsertAccountCredentialCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}

/// <summary>Validator for <see cref="DeleteAccountCredentialCommand"/>.</summary>
public sealed class DeleteAccountCredentialCommandValidator : AbstractValidator<DeleteAccountCredentialCommand>
{
    public DeleteAccountCredentialCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.CredentialId).NotEmpty();
    }
}

/// <summary>Validator for <see cref="UpdateAccountSecurityCommand"/>.</summary>
public sealed class UpdateAccountSecurityCommandValidator : AbstractValidator<UpdateAccountSecurityCommand>
{
    public UpdateAccountSecurityCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}

/// <summary>Validator for <see cref="UpsertAccountDeviceCommand"/>.</summary>
public sealed class UpsertAccountDeviceCommandValidator : AbstractValidator<UpsertAccountDeviceCommand>
{
    public UpsertAccountDeviceCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}

/// <summary>Validator for <see cref="DeleteAccountDeviceCommand"/>.</summary>
public sealed class DeleteAccountDeviceCommandValidator : AbstractValidator<DeleteAccountDeviceCommand>
{
    public DeleteAccountDeviceCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.DeviceId).NotEmpty();
    }
}

/// <summary>Validator for <see cref="CreateAccountGovernanceActionCommand"/>.</summary>
public sealed class CreateAccountGovernanceActionCommandValidator : AbstractValidator<CreateAccountGovernanceActionCommand>
{
    public CreateAccountGovernanceActionCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}

/// <summary>Validator for <see cref="RevokeAccountDelegationCommand"/>.</summary>
public sealed class RevokeAccountDelegationCommandValidator : AbstractValidator<RevokeAccountDelegationCommand>
{
    public RevokeAccountDelegationCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.DelegationId).NotEmpty();
    }
}

/// <summary>Validator for <see cref="CreateInspectorPassCommand"/>.</summary>
public sealed class CreateInspectorPassCommandValidator : AbstractValidator<CreateInspectorPassCommand>
{
    public CreateInspectorPassCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}

/// <summary>Validator for <see cref="UpdateAccountPrivacyCommand"/>.</summary>
public sealed class UpdateAccountPrivacyCommandValidator : AbstractValidator<UpdateAccountPrivacyCommand>
{
    public UpdateAccountPrivacyCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}

/// <summary>Validator for <see cref="ExportAccountPortabilityArchiveCommand"/>.</summary>
public sealed class ExportAccountPortabilityArchiveCommandValidator : AbstractValidator<ExportAccountPortabilityArchiveCommand>
{
    public ExportAccountPortabilityArchiveCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}

/// <summary>Validator for <see cref="UpdateAccountPreferencesCommand"/>.</summary>
public sealed class UpdateAccountPreferencesCommandValidator : AbstractValidator<UpdateAccountPreferencesCommand>
{
    public UpdateAccountPreferencesCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}

/// <summary>Validator for <see cref="UpdateAccountAccessibilityCommand"/>.</summary>
public sealed class UpdateAccountAccessibilityCommandValidator : AbstractValidator<UpdateAccountAccessibilityCommand>
{
    public UpdateAccountAccessibilityCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}

/// <summary>Validator for <see cref="UpdateAccountAiCopilotCommand"/>.</summary>
public sealed class UpdateAccountAiCopilotCommandValidator : AbstractValidator<UpdateAccountAiCopilotCommand>
{
    public UpdateAccountAiCopilotCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}

/// <summary>Validator for <see cref="UpdateAccountNotificationsCommand"/>.</summary>
public sealed class UpdateAccountNotificationsCommandValidator : AbstractValidator<UpdateAccountNotificationsCommand>
{
    public UpdateAccountNotificationsCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}

/// <summary>Validator for <see cref="CreateAccountPlanActionCommand"/>.</summary>
public sealed class CreateAccountPlanActionCommandValidator : AbstractValidator<CreateAccountPlanActionCommand>
{
    public CreateAccountPlanActionCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}

/// <summary>Validator for <see cref="CreateAccountBillingItemCommand"/>.</summary>
public sealed class CreateAccountBillingItemCommandValidator : AbstractValidator<CreateAccountBillingItemCommand>
{
    public CreateAccountBillingItemCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}

/// <summary>Validator for <see cref="CreateAccountIntegrationItemCommand"/>.</summary>
public sealed class CreateAccountIntegrationItemCommandValidator : AbstractValidator<CreateAccountIntegrationItemCommand>
{
    public CreateAccountIntegrationItemCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
    }
}

/// <summary>Validator for <see cref="DeleteAccountIntegrationItemCommand"/>.</summary>
public sealed class DeleteAccountIntegrationItemCommandValidator : AbstractValidator<DeleteAccountIntegrationItemCommand>
{
    public DeleteAccountIntegrationItemCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Kind).NotEmpty();
        RuleFor(v => v.ItemId).NotEmpty();
    }
}
