using Core.Application.Abstractions;
using CRM.Application;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

public class CrmEntityTypeCatalogTests
{
    [Fact]
    public void Register_ShouldRegisterAllFourCrmEntityTypesWithMatchingPermissionResources()
    {
        // Arrange
        var catalog = new CrmEntityTypeCatalog();
        var registry = Substitute.For<IEntityTypeRegistry>();

        // Act
        catalog.Register(registry);

        // Assert: All 4 entities registered with correct permission resources matching Option A
        registry
            .Received(1)
            .Register(
                key: "crm.lead",
                owningModule: "CRM",
                displayNameEn: "Lead",
                displayNameAr: "العميل المحتمل",
                permissionResource: "crm.leads",
                hasFrontendScreen: true
            );

        registry
            .Received(1)
            .Register(
                key: "crm.account",
                owningModule: "CRM",
                displayNameEn: "Account",
                displayNameAr: "الحساب التجاري",
                permissionResource: "crm.accounts",
                hasFrontendScreen: true
            );

        registry
            .Received(1)
            .Register(
                key: "crm.contact",
                owningModule: "CRM",
                displayNameEn: "Contact",
                displayNameAr: "جهة الاتصال",
                permissionResource: "crm.contacts",
                hasFrontendScreen: true
            );

        registry
            .Received(1)
            .Register(
                key: "crm.opportunity",
                owningModule: "CRM",
                displayNameEn: "Opportunity",
                displayNameAr: "الفرصة البيعية",
                permissionResource: "crm.opportunities",
                hasFrontendScreen: true
            );
    }
}
