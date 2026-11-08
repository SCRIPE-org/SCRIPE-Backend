// FILE-EXCEPTION: file length
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>Command to add a coaching/safeguarding credential or update the administrator's Digital Approval Seal.</summary>
[AllowDelegatedExecution("credentials.manage")]
public sealed record UpsertAccountCredentialCommand(
    UpsertAccountCredentialRequest Payload
) : ICommand<Guid>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to soft-delete a credential owned by the administrator.</summary>
[RespectTravelShield]
public sealed record DeleteAccountCredentialCommand(
    Guid CredentialId
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to update Zero-Trust Security settings, Travel Shield, CIDR geo-fence, Duress PIN, or trigger Emergency Lockdown.</summary>
[RequireSudoVerification]
public sealed record UpdateAccountSecurityCommand(
    UpdateAccountSecuritySliceRequest Payload
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[] RowVersion { get; set; } = default!;
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to register a field hardware device or trigger an Offline Stadium Dead-Zone Sync.</summary>
public sealed record UpsertAccountDeviceCommand(
    UpsertAccountDeviceRequest Payload
) : ICommand<Guid>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to revoke a field hardware device or wearable telemetry bridge.</summary>
[RespectTravelShield]
public sealed record DeleteAccountDeviceCommand(
    Guid DeviceId
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to create a time-bounded Acting-As delegation, update succession custody, or log Break-Glass elevation.</summary>
[RequireSudoVerification]
[RespectTravelShield]
public sealed record CreateAccountGovernanceActionCommand(
    CreateAccountGovernanceActionRequest Payload
) : ICommand<Guid>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to revoke an active Acting-As delegation.</summary>
public sealed record RevokeAccountDelegationCommand(
    Guid DelegationId
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to issue a time-boxed External FIFA/League Inspector Read-Only Audit Pass.</summary>
[RequireSudoVerification]
public sealed record CreateInspectorPassCommand(
    CreateInspectorPassRequest Payload
) : ICommand<InspectorPassResponse>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to update the client-side AES-256-GCM Personal Vault ciphertext and AI telemetry consent.</summary>
[RespectTravelShield]
public sealed record UpdateAccountPrivacyCommand(
    UpdateAccountPrivacySliceRequest Payload
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[] RowVersion { get; set; } = default!;
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to generate a signed GDPR / FIFA Data Portability Archive and Emergency Recovery Kit.</summary>
[RequireSudoVerification]
public sealed record ExportAccountPortabilityArchiveCommand
    : ICommand<PrivacyPortabilityExportResponse>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to update workstation ergonomics, Privacy Blur (Alt+P), hotkeys, and saved presets.</summary>
public sealed record UpdateAccountPreferencesCommand(
    UpdateAccountPreferencesSliceRequest Payload
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[] RowVersion { get; set; } = default!;
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to update Pitch-Side Sunlight Mode, Color-Blind Palette, and Regional Telemetry units.</summary>
public sealed record UpdateAccountAccessibilityCommand(
    UpdateAccountAccessibilitySliceRequest Payload
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[] RowVersion { get; set; } = default!;
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to update SCRIPE AI Tactical Copilot persona, metric weights, and UTC briefing schedule.</summary>
public sealed record UpdateAccountAiCopilotCommand(
    UpdateAccountAiCopilotSliceRequest Payload
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[] RowVersion { get; set; } = default!;
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to update Multi-Channel Alert Routing Matrix and Match-Day Kickoff Focus Mode.</summary>
public sealed record UpdateAccountNotificationsCommand(
    UpdateAccountNotificationsSliceRequest Payload
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[] RowVersion { get; set; } = default!;
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to submit a Role Access Request, Edition Upgrade Request, or rotate the 6-digit Support PIN.</summary>
public sealed record CreateAccountPlanActionCommand(
    CreateAccountPlanActionRequest Payload
) : ICommand<string>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to submit a B2B Executive Scouting/Travel Expense item or Guardian Wallet credit request.</summary>
public sealed record CreateAccountBillingItemCommand(
    CreateAccountBillingItemRequest Payload
) : ICommand<string>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to create a Personal Access Token (PAT), SSH/GPG Signing Key, HMAC Webhook, or rotate CalDAV token.</summary>
[RequireSudoVerification]
[RespectTravelShield]
public sealed record CreateAccountIntegrationItemCommand(
    CreateAccountIntegrationItemRequest Payload
) : ICommand<CreateAccountIntegrationItemResponse>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}

/// <summary>Command to revoke or delete a PAT, SSH/GPG key, or Personal Webhook.</summary>
[RespectTravelShield]
public sealed record DeleteAccountIntegrationItemCommand(
    string Kind,
    Guid ItemId
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SovereignAccount:"];
}
