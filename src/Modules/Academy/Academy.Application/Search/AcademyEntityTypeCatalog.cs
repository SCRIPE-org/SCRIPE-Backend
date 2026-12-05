using Core.Application.Abstractions;

namespace Academy.Application.Search;

/// <summary>
/// Authoritative entity-type catalog for the Academy module.
/// Registers all 9 Academy bounded entities with <see cref="IEntityTypeRegistry"/>
/// so cross-module lookups, custom fields, and owned-media authorization work uniformly.
/// </summary>
public sealed class AcademyEntityTypeCatalog : IEntityTypeCatalog
{
    /// <inheritdoc />
    public void Register(IEntityTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        registry.Register(
            "academy.season",
            "Academy",
            "Academy Season",
            "الموسم الأكاديمي",
            "academy-programs",
            hasFrontendScreen: true
        );
        registry.Register(
            "academy.program",
            "Academy",
            "Academy Program",
            "البرنامج التدريبي",
            "academy-programs",
            hasFrontendScreen: true
        );
        registry.Register(
            "academy.offering",
            "Academy",
            "Program Offering",
            "عرض البرنامج",
            "academy-offerings",
            hasFrontendScreen: true
        );
        registry.Register(
            "academy.athlete",
            "Academy",
            "Academy Athlete",
            "الرياضي",
            "academy-athletes",
            hasFrontendScreen: true
        );
        registry.Register(
            "academy.trial",
            "Academy",
            "Academy Trial",
            "تجربة الأداء",
            "academy-trials",
            hasFrontendScreen: true
        );
        registry.Register(
            "academy.enrollment",
            "Academy",
            "Academy Enrollment",
            "التسجيل",
            "academy-enrollments",
            hasFrontendScreen: true
        );
        registry.Register(
            "academy.group",
            "Academy",
            "Training Group",
            "المجموعة التدريبية",
            "academy-groups",
            hasFrontendScreen: true
        );
        registry.Register(
            "academy.session",
            "Academy",
            "Training Session",
            "الحصة التدريبية",
            "academy-sessions",
            hasFrontendScreen: true
        );
        registry.Register(
            "academy.external-location",
            "Academy",
            "External Location",
            "موقع خارجي",
            "academy-locations",
            hasFrontendScreen: true
        );
    }
}
