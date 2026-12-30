using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// B2B account and contact contact-reference seed helpers for the sovereign <c>SCRIPE</c>
/// internal tenant under <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private readonly record struct ScripeSeededAccountIds(
        Guid ClubAccountId,
        Guid FederationAccountId,
        Guid AcademyAccountId,
        Guid ResortAccountId,
        Guid HeritageClubAccountId,
        Guid DeltaGymAccountId
    );

    private static async Task<ScripeSeededAccountIds> SeedScripeAccountsAsync(
        CRMDbContext context,
        Guid tenantId,
        Guid userId,
        string currency,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var clubAccountId = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmAccountContactRef",
            1
        );
        var fedAccountId = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmAccountContactRef",
            2
        );
        var academyAccountId = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmAccountContactRef",
            3
        );
        var resortAccountId = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmAccountContactRef",
            4
        );
        var heritageClubAccountId = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmAccountContactRef",
            5
        );
        var deltaGymAccountId = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmAccountContactRef",
            6
        );

        var accountSpecs = new[]
        {
            (
                Id: clubAccountId,
                CanonicalContactId: DevSeedConstants.GetScripeDemoClubOrgContactId(tenantId),
                Tier: "Enterprise",
                OwnerId: userId,
                Notes: "Flagship Cairo multi-sport club evaluating SCRIPE Venue, CRM, and Member Portal."
            ),
            (
                Id: fedAccountId,
                CanonicalContactId: DevSeedConstants.GetScripeDemoFederationOrgContactId(tenantId),
                Tier: "Ultra",
                OwnerId: DevSeedConstants.GetScripeCrmManagerUserId(tenantId),
                Notes: "National padel & academy federation governing 18 regional partner venues in Egypt."
            ),
            (
                Id: academyAccountId,
                CanonicalContactId: DevSeedConstants.GetScripeDemoAcademyOrgContactId(tenantId),
                Tier: "Enterprise",
                OwnerId: DevSeedConstants.GetScripeCrmManagerUserId(tenantId),
                Notes: "Multi-branch youth football and coaching academy deploying full-stack SCRIPE Academy & Venue OS."
            ),
            (
                Id: resortAccountId,
                CanonicalContactId: DevSeedConstants.GetScripeDemoResortOrgContactId(tenantId),
                Tier: "Enterprise",
                OwnerId: userId,
                Notes: "Red Sea luxury hospitality group operating racquet courts, aquatics centers, and member clubs."
            ),
            (
                Id: heritageClubAccountId,
                CanonicalContactId: DevSeedConstants.GetScripeDemoHeritageClubOrgContactId(tenantId),
                Tier: "Enterprise",
                OwnerId: userId,
                Notes: "Historic Cairo sporting club operating SCRIPE Venue scheduling and bilingual member portal."
            ),
            (
                Id: deltaGymAccountId,
                CanonicalContactId: DevSeedConstants.GetScripeDemoDeltaGymOrgContactId(tenantId),
                Tier: "MidMarket",
                OwnerId: DevSeedConstants.GetScripeCrmManagerUserId(tenantId),
                Notes: "Regional multi-city fitness franchise evaluating migration off legacy ERP infrastructure."
            ),
        };

        foreach (var spec in accountSpecs)
        {
            if (
                await context
                    .AccountContactRefs.IgnoreQueryFilters()
                    .AnyAsync(a => a.Id == spec.Id, ct)
            )
            {
                continue;
            }

            await context.AccountContactRefs.AddAsync(
                new CrmAccountContactRef
                {
                    Id = spec.Id,
                    TenantId = tenantId,
                    CanonicalContactId = spec.CanonicalContactId,
                    ContactTypeSnapshot = ContactTypeSnapshot.Organization,
                    CommercialTierCode = spec.Tier,
                    PreferredCurrencyCode = currency,
                    OwnerUserId = spec.OwnerId,
                    CommercialNotes = spec.Notes,
                    CreatedAt = utcNow.AddMonths(-2),
                    ModifiedAt = utcNow.AddDays(-7),
                },
                ct
            );

            await context.ContactCorrelations.AddAsync(
                new CrmContactOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "AccountContactRef",
                    CrmEntityId = spec.Id,
                    CanonicalContactId = spec.CanonicalContactId,
                    CorrelationKind = "DirectLink",
                    CorrelatedAtUtc = utcNow.AddMonths(-2),
                    CreatedAt = utcNow.AddMonths(-2),
                    ModifiedAt = utcNow.AddMonths(-2),
                },
                ct
            );
        }

        return new ScripeSeededAccountIds(
            clubAccountId,
            fedAccountId,
            academyAccountId,
            resortAccountId,
            heritageClubAccountId,
            deltaGymAccountId
        );
    }

    private static async Task<(
        Guid DirectorContactId,
        Guid OpsLeadContactId
    )> SeedScripeContactsAsync(
        CRMDbContext context,
        Guid tenantId,
        Guid userId,
        Guid clubAccountId,
        Guid fedAccountId,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var directorContactId = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmPersonContactRef",
            1
        );
        var opsLeadContactId = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmPersonContactRef",
            2
        );

        var contactSpecs = new[]
        {
            (
                Id: directorContactId,
                PersonContactId: DevSeedConstants.GetScripeDemoDirectorContactId(tenantId),
                AccountId: clubAccountId,
                Title: "Chief Commercial Officer",
                Department: "Executive Management",
                OwnerId: userId,
                Notes: "Executive sponsor for multi-branch SCRIPE platform adoption."
            ),
            (
                Id: opsLeadContactId,
                PersonContactId: DevSeedConstants.GetScripeDemoOpsLeadContactId(tenantId),
                AccountId: fedAccountId,
                Title: "Director of Federation Operations",
                Department: "Tournament & Venue Network",
                OwnerId: DevSeedConstants.GetScripeCrmSalesRepUserId(tenantId),
                Notes: "Primary operational evaluator for nationwide court scheduling rollout."
            ),
        };

        foreach (var spec in contactSpecs)
        {
            if (
                await context
                    .PersonContactRefs.IgnoreQueryFilters()
                    .AnyAsync(c => c.Id == spec.Id, ct)
            )
            {
                continue;
            }

            await context.PersonContactRefs.AddAsync(
                new CrmPersonContactRef
                {
                    Id = spec.Id,
                    TenantId = tenantId,
                    PersonContactId = spec.PersonContactId,
                    PrimaryAccountId = spec.AccountId,
                    JobTitleSnapshot = spec.Title,
                    DepartmentName = spec.Department,
                    OwnerUserId = spec.OwnerId,
                    CommercialNotes = spec.Notes,
                    CreatedAt = utcNow.AddMonths(-2),
                    ModifiedAt = utcNow.AddDays(-5),
                },
                ct
            );

            await context.ContactCorrelations.AddAsync(
                new CrmContactOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "PersonContactRef",
                    CrmEntityId = spec.Id,
                    CanonicalContactId = spec.PersonContactId,
                    CorrelationKind = "DirectLink",
                    CorrelatedAtUtc = utcNow.AddMonths(-2),
                    CreatedAt = utcNow.AddMonths(-2),
                    ModifiedAt = utcNow.AddMonths(-2),
                },
                ct
            );
        }

        return (directorContactId, opsLeadContactId);
    }
}
