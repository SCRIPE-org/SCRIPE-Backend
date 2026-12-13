using Core.Application.Abstractions;

namespace Hrms.Application;

/// <summary>
/// Registers the Hrms canonical entity-type keys for audit logs, entity lookups, and custom fields.
/// </summary>
public sealed class HrmsEntityTypeCatalog : IEntityTypeCatalog
{
    /// <inheritdoc />
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register("hrms.staff-member", "Hrms", "Staff Member", "الموظف", "staff-members");
        registry.Register(
            "hrms.employment-record",
            "Hrms",
            "Employment Record",
            "سجل التوظيف",
            "employment-records"
        );
        registry.Register(
            "hrms.staff-assignment",
            "Hrms",
            "Staff Assignment",
            "تكليف الموظف",
            "staff-assignments"
        );
        registry.Register(
            "hrms.staff-competency",
            "Hrms",
            "Staff Competency",
            "كفاءة الموظف",
            "staff-competencies"
        );
        registry.Register(
            "hrms.qualification",
            "Hrms",
            "Qualification",
            "المؤهل",
            "qualifications"
        );
        registry.Register(
            "hrms.certification",
            "Hrms",
            "Certification",
            "الشهادة",
            "certifications"
        );
        registry.Register(
            "hrms.staff-availability",
            "Hrms",
            "Staff Availability",
            "توفر الموظف",
            "staff-availabilities"
        );
    }
}
