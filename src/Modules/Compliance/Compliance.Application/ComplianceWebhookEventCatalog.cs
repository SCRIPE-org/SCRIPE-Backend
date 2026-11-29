using Core.Application.Abstractions;

namespace Compliance.Application;

/// <summary>
/// Declares all webhook event types owned by the Compliance module.
/// Implements <see cref="IWebhookEventCatalog"/> for auto-discovery at startup.
/// </summary>
internal sealed class ComplianceWebhookEventCatalog : IWebhookEventCatalog
{
    public void Register(IWebhookEventRegistry registry)
    {
        // ─── DSR Lifecycle ─────────────────────────────────────────
        registry.Register(
            "compliance.dsr_submitted",
            "Compliance DSR",
            "Data Subject Request submitted"
        );
        registry.Register(
            "compliance.dsr_status_changed",
            "Compliance DSR",
            "DSR status changed (e.g., InProgress, Approved, Rejected)"
        );
        registry.Register(
            "compliance.dsr_sla_escalated",
            "Compliance DSR",
            "DSR SLA deadline approached and escalated"
        );
        registry.Register("compliance.dsr_completed", "Compliance DSR", "DSR execution completed");
        registry.Register(
            "compliance.dsr_erasure_confirmed",
            "Compliance DSR",
            "DSR erasure confirmed and executed"
        );
        registry.Register("compliance.dsr_cancelled", "Compliance DSR", "DSR cancelled");

        // ─── Consent Lifecycle ─────────────────────────────────────
        registry.Register(
            "compliance.consent_granted",
            "Compliance Consent",
            "Consent granted for a purpose"
        );
        registry.Register(
            "compliance.consent_withdrawn",
            "Compliance Consent",
            "Consent withdrawn for a purpose"
        );

        // ─── Retention Lifecycle ───────────────────────────────────
        registry.Register(
            "compliance.retention_policy_updated",
            "Compliance Retention",
            "Retention policy updated"
        );
        registry.Register(
            "compliance.retention_execution_completed",
            "Compliance Retention",
            "Retention cleanup job execution completed"
        );

        // ─── Reports Lifecycle ─────────────────────────────────────
        registry.Register(
            "compliance.report_generated",
            "Compliance Reports",
            "Compliance report generation completed"
        );
        registry.Register(
            "compliance.report_failed",
            "Compliance Reports",
            "Compliance report generation failed"
        );
    }
}
