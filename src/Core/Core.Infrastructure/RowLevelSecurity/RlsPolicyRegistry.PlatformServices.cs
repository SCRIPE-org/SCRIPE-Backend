using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Manifest;

/// <summary>
/// Declarative RLS policy classifications for platform services modules:
/// Analytics, Communication, Compliance, CustomFields, DataTransfer, Hrms, Integrations, Media, and Plugins.
/// </summary>
internal static class RlsPlatformServicesManifest
{
    public static void Register(RlsManifestBuilder builder)
    {
        // ANALYTICS (2 domain entities + 3 shared = 5)
        builder.Hybrid("Analytics", "AnalyticsDailyMetric", "AnalyticsEvent");

        // COMMUNICATION (6 domain entities + 3 shared = 9)
        builder.Strict("Communication", "ChannelConfiguration", "SentSmsLog");
        builder.Hybrid("Communication", "SentEmailLog");
        builder.InheritedRead("Communication", "MessageTemplate");
        builder.Child("Communication", "DeliveryAttempt", "SentEmailLog", "SentEmailLogId");
        builder.Child("Communication", "MessageTemplateVersion", "MessageTemplate", "TemplateId");

        // COMPLIANCE (11 domain entities + 3 shared = 14)
        builder.Strict("Compliance", "ConsentRecord", "ConsentSnapshot");
        builder.Hybrid(
            "Compliance",
            "ComplianceReport",
            "DataSubjectRequest",
            "DsrModuleExecution",
            "DsrStatusHistory"
        );
        builder.InheritedRead("Compliance", "RetentionPolicy");
        builder.InheritedRead("Compliance", "DataInventoryItem");
        builder.Child(
            "Compliance",
            "RetentionExecution",
            "RetentionPolicy",
            "RetentionPolicyId",
            allowPlatformScope: true,
            inheritParentGlobalRead: false,
            notes: "Operational retention job logs are strictly tenant-isolated (never inherit global policy reads); platform scope retains full audit visibility."
        );
        builder.PlatformGlobalWriteFenced("Compliance", "RegulationProfile", "ConsentPurpose");

        // CUSTOMFIELDS (17 domain entities + 3 shared = 20)
        builder.Hybrid(
            "CustomFields",
            "CustomFieldEncryptionAuditLog",
            "CustomFieldMigrationSession",
            "CustomFieldTenantEncryptionKey",
            "CustomFieldValue",
            "EntityFieldValue",
            "EntityFieldValueOption",
            "FieldValueSnapshot"
        );
        builder.InheritedRead(
            "CustomFields",
            "CustomField",
            globalFlagClrName: "IsGloballyAvailable"
        );
        builder.InheritedRead("CustomFields", "OptionSet");
        builder.InheritedRead("CustomFields", "OptionSetVersion");
        builder.InheritedRead("CustomFields", "OptionSetItem");
        builder.InheritedRead("CustomFields", "FieldGroup");
        builder.InheritedRead("CustomFields", "FieldDefinition");
        builder.InheritedRead("CustomFields", "FieldVersion");
        builder.InheritedRead("CustomFields", "FieldOption");
        builder.InheritedRead("CustomFields", "FieldVisibilityRule");
        builder.PlatformGlobalWriteFenced("CustomFields", "ExtensibleEntityType");

        // DATATRANSFER (3 domain entities + 3 shared = 6)
        builder.Hybrid(
            "DataTransfer",
            "DataTransferJob",
            "ExternalLegacyKeyMap",
            "SavedMappingPreset"
        );

        // HRMS (35 domain entities + 3 shared = 38)
        builder.Hybrid(
            "Hrms",
            "AttendanceRecord",
            "AttendanceRecordCorrection",
            "Candidate",
            "CandidateActivity",
            "CandidateDocument",
            "CandidateInterview",
            "Certification",
            "CompensationComponent",
            "CompensationRecord",
            "EmploymentContract",
            "EmploymentLifecycleChange",
            "EmploymentRecord",
            "JobDefinition",
            "JobGrade",
            "LeaveBalance",
            "LeaveBalanceMovement",
            "LeaveRequest",
            "LeaveType",
            "PayrollEmployeeResult",
            "PayrollLineItem",
            "PayrollPeriod",
            "PayrollRun",
            "PublicHoliday",
            "Qualification",
            "ShiftTemplate",
            "StaffAssignment",
            "StaffAvailability",
            "StaffCompetency",
            "StaffDocument",
            "StaffMember",
            "StaffPersonalRecord",
            "StaffScheduleAssignment",
            "StaffShiftAssignment",
            "WorkSchedule",
            "WorkScheduleDay",
            "HrmsProject",
            "ConstructionSite",
            "ProjectStaffAssignment",
            "DailyWageAttendanceEntry",
            "ProjectLabourCostBatch",
            "ProjectLabourCostLine",
            "EmployeeAdvance",
            "EmployeeAdvanceRepayment",
            "EmployeePenalty",
            "EmployeeCustody",
            "PayrollBankPaymentBatch",
            "PayrollBankPaymentItem",
            "EndOfServiceSettlement"
        );

        // INTEGRATIONS (7 domain entities + 3 shared = 10)
        builder.Strict(
            "Integrations",
            "ApiKey",
            "ApiKeyUsageLog",
            "ApiKeyDailyStats",
            "ApiKeyScopeChangeLog"
        );
        builder.Hybrid("Integrations", "WebhookSubscription", "WebhookDeliveryLog");
        builder.Add(
            new RlsEntityPolicySpec(
                "Integration",
                "Integrations",
                RlsTableTier.PlatformGlobalWriteFenced,
                TenantIdColumnClrName: null,
                Notes: "Skeleton catalog entity without TenantId: globally readable, writes fenced to platform scope."
            )
        );

        // MEDIA (4 domain entities + 3 shared = 7)
        builder.Strict("Media", "MediaAccessGrant", "MediaFolder");
        builder.Hybrid("Media", "Medias");
        builder.InheritedRead("Media", "MediaFile");

        // PLUGINS (8 domain entities + 3 shared = 11)
        builder.Strict(
            "Plugins",
            "PluginApiKey",
            "PluginDataStore",
            "PluginExecutionLog",
            "PluginInstallation",
            "PluginPermissionGrant",
            "PluginWebhookSubscription"
        );
        builder.Add(
            new RlsEntityPolicySpec(
                "PluginDefinition",
                "Plugins",
                RlsTableTier.HybridGlobalInheritedRead,
                TenantIdColumnClrName: "DeveloperTenantId",
                AllowPlatformScope: true,
                Notes: "First-party (DeveloperTenantId IS NULL) and Published (Status=4) plugins are readable; drafts and writes are fenced to owning DeveloperTenantId or platform scope.",
                PublicReadFlagClrName: "Status",
                PublicReadIntValue: 4
            )
        );
        builder.Child(
            "Plugins",
            "PluginVersion",
            "PluginDefinition",
            "PluginDefinitionId",
            allowPlatformScope: true,
            inheritParentGlobalRead: true,
            notes: "Versions of first-party or Published plugins are readable; draft versions and all writes are fenced to owning DeveloperTenantId or platform scope."
        );
    }
}
