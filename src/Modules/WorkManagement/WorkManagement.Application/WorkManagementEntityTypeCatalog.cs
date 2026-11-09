using Core.Application.Abstractions;

namespace WorkManagement.Application;

/// <summary>
/// Registers WorkManagement's one entity type. Ships its own catalog per the
/// pattern CoreEntityTypeCatalog.cs documents for modules beyond the
/// foundational three (OrganizationCore/PartyKernel/Hrms).
/// </summary>
public sealed class WorkManagementEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register(
            "workmanagement.work-item",
            "WorkManagement",
            "Work Item",
            "بند العمل",
            "work-items"
        );
    }
}
