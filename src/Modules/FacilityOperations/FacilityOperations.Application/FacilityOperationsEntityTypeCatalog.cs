using Core.Application.Abstractions;

namespace FacilityOperations.Application;

public sealed class FacilityOperationsEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register("facilityoperations.venue-profile", "FacilityOperations", "Venue Profile", "الملف التشغيلي للمنشأة", "venue-profiles");
        registry.Register("facilityoperations.facility", "FacilityOperations", "Facility", "المرفق", "facilities");
        registry.Register("facilityoperations.facility-resource-profile", "FacilityOperations", "Facility Resource Profile", "ملف مورد المرفق", "facility-resource-profiles");
    }
}
