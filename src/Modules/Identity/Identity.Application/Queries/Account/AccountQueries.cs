using Core.Application.Common;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>Query to retrieve the consolidated Sovereign Account Context for the Telemetry HUD and Posture Ring.</summary>
public sealed record GetAccountContextQuery : IQuery<Result<AccountContextResponse>>;

/// <summary>Query to retrieve the administrator's Executive Dossier, Tactical Identity, and Multi-Club Memberships.</summary>
public sealed record GetAccountDossierQuery : IQuery<Result<AccountDossierResponse>>;

/// <summary>Query to retrieve the administrator's Coaching Licenses, SafeSport Clearances, and Digital Approval Seal.</summary>
public sealed record GetAccountCredentialsQuery : IQuery<Result<AccountCredentialsSliceDto>>;

/// <summary>Query to retrieve the administrator's Zero-Trust Security posture, Travel Shield, CIDR Policy, and Sudo state.</summary>
public sealed record GetAccountSecurityQuery : IQuery<Result<AccountSecuritySliceDto>>;

/// <summary>Query to retrieve the administrator's Active Session Radar and SCRIPE Coach App QR pairing token.</summary>
public sealed record GetAccountSessionsQuery : IQuery<Result<AccountSessionsSliceDto>>;

/// <summary>Query to retrieve the administrator's Field Hardware, Pitch-Side Tablets, and Wearable Telemetry Bridges.</summary>
public sealed record GetAccountDevicesQuery : IQuery<Result<AccountDevicesSliceDto>>;

/// <summary>Query to retrieve the administrator's PBAC Effective Permission Matrix, Provenance Lineage, and Delegations.</summary>
public sealed record GetAccountGovernanceQuery : IQuery<Result<AccountGovernanceSliceDto>>;

/// <summary>Query to retrieve the administrator's SOC2 Tamper-Evident Hash-Chained Audit Ledger.</summary>
public sealed record GetAccountActivityQuery(int Count = 50) : IQuery<Result<AccountActivitySliceDto>>;

/// <summary>Query to retrieve the administrator's AES-256-GCM Personal Vault ciphertext and Data Sovereignty controls.</summary>
public sealed record GetAccountPrivacyQuery : IQuery<Result<AccountPrivacySliceDto>>;

/// <summary>Query to retrieve the administrator's Workstation Ergonomics, Privacy Blur, and Hotkey Launchpad settings.</summary>
public sealed record GetAccountPreferencesQuery : IQuery<Result<AccountPreferencesSliceDto>>;

/// <summary>Query to retrieve the administrator's Pitch-Side Sunlight Mode, Color-Blind Palette, and Regional Telemetry units.</summary>
public sealed record GetAccountAccessibilityQuery : IQuery<Result<AccountAccessibilitySliceDto>>;

/// <summary>Query to retrieve the administrator's SCRIPE AI Tactical Copilot Persona and Morning Briefing schedule.</summary>
public sealed record GetAccountAiCopilotQuery : IQuery<Result<AccountAiCopilotSliceDto>>;

/// <summary>Query to retrieve the administrator's Multi-Channel Alert Matrix and Match-Day Kickoff Focus Mode settings.</summary>
public sealed record GetAccountNotificationsQuery : IQuery<Result<AccountNotificationsSliceDto>>;

/// <summary>Query to retrieve the administrator's Active Edition, Contract Countdown, 3-State Feature Matrix, and Quotas.</summary>
public sealed record GetAccountPlanQuery : IQuery<Result<AccountPlanSliceDto>>;

/// <summary>Query to retrieve the administrator's B2B Executive Scouting Expense Vault and B2B2C Guardian Wallet.</summary>
public sealed record GetAccountBillingQuery : IQuery<Result<AccountBillingSliceDto>>;

/// <summary>Query to retrieve the administrator's Personal Access Tokens, SSH/GPG Keys, CalDAV Feed, and HMAC Webhooks.</summary>
public sealed record GetAccountIntegrationsQuery : IQuery<Result<AccountIntegrationsSliceDto>>;
