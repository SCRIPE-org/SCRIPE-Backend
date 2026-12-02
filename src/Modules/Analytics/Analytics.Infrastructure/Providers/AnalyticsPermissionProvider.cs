using Core.Application.Abstractions.Seeding;

namespace Analytics.Infrastructure.Providers;

/// <summary>
/// Analytics module permission provider.
///
/// The Analytics Event Foundation is an internal kernel: metric events are
/// recorded in-process by other modules (via IAnalyticsRecorder), never created,
/// edited, or deleted by users. The only operator-facing surface is READING the
/// event stream and its daily projection, so this module owns a single
/// view-only permission — deliberately not the standard CRUD set.
///
/// OWNED RESOURCES: analytics-events (view only)
/// </summary>
public sealed class AnalyticsPermissionProvider : IModulePermissionProvider
{
    public string ModuleName => "Analytics";

    public IReadOnlyList<PermissionDefinition> GetPermissions() =>
        new List<PermissionDefinition>
        {
            new(
                Resource: "analytics-events",
                Action: "view",
                DescriptionEn: "View the recorded analytics metric-event stream and its daily operational projection.",
                DescriptionAr: "عرض تدفق أحداث القياس المسجلة وإسقاطها التشغيلي اليومي.",
                NameEn: "View Analytics Events",
                NameAr: "عرض أحداث التحليلات",
                Category: "Analytics Management",
                RequiredModule: "Analytics",
                RequiredFeature: "Analytics.Enabled"
            ),
        }.AsReadOnly();
}
