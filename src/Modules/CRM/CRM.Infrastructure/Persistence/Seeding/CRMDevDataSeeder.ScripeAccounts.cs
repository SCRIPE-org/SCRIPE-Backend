using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// B2B account and contact party-reference seed helpers for the sovereign <c>SCRIPE</c>
/// internal tenant under <see cref="CRMDevDataSeeder"/>.
/// </summary>
public partial class CRMDevDataSeeder
{
    private static async Task<(Guid ClubAccountId, Guid FederationAccountId)> SeedScripeAccountsAsync(
        CRMDbContext context,
        Guid tenantId,
        Guid adminUserId,
        string currency,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var clubAccountId = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmAccountPartyRef",
            1
        );
        var fedAccountId = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmAccountPartyRef",
            2
        );

        var accountSpecs = new[]
        {
            (
                Id: clubAccountId,
                PartyId: DevSeedConstants.ScripeDemoClubOrgPartyId,
                Tier: "Enterprise",
                OwnerId: adminUserId,
                Notes:
                    "Flagship Cairo multi-sport club evaluating SCRIPE Venue, CRM, and Member Portal."
            ),
            (
                Id: fedAccountId,
                PartyId: DevSeedConstants.ScripeDemoFederationOrgPartyId,
                Tier: "Ultra",
                OwnerId: DevSeedConstants.ScripeCrmManagerAdminId,
                Notes:
                    "National padel & academy federation governing 18 regional partner venues in Egypt."
            ),
        };

        foreach (var spec in accountSpecs)
        {
            if (
                await context
                    .AccountPartyRefs.IgnoreQueryFilters()
                    .AnyAsync(a => a.Id == spec.Id, ct)
            )
            {
                continue;
            }

            await context.AccountPartyRefs.AddAsync(
                new CrmAccountPartyRef
                {
                    Id = spec.Id,
                    TenantId = tenantId,
                    PartyId = spec.PartyId,
                    PartyTypeSnapshot = PartyTypeSnapshot.Organization,
                    CommercialTierCode = spec.Tier,
                    PreferredCurrencyCode = currency,
                    OwnerUserId = spec.OwnerId,
                    CommercialNotes = spec.Notes,
                    CreatedAt = utcNow.AddMonths(-2),
                    ModifiedAt = utcNow.AddDays(-7),
                },
                ct
            );

            await context.PartyCorrelations.AddAsync(
                new CrmPartyOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "AccountPartyRef",
                    CrmEntityId = spec.Id,
                    PartyId = spec.PartyId,
                    CorrelationKind = "DirectLink",
                    CorrelatedAtUtc = utcNow.AddMonths(-2),
                    CreatedAt = utcNow.AddMonths(-2),
                    ModifiedAt = utcNow.AddMonths(-2),
                },
                ct
            );
        }

        return (clubAccountId, fedAccountId);
    }

    private static async Task<(
        Guid DirectorContactId,
        Guid OpsLeadContactId
    )> SeedScripeContactsAsync(
        CRMDbContext context,
        Guid tenantId,
        Guid adminUserId,
        Guid clubAccountId,
        Guid fedAccountId,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var directorContactId = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmContactPartyRef",
            1
        );
        var opsLeadContactId = DevSeedConstants.CreateDeterministicGuid(
            tenantId,
            "CrmContactPartyRef",
            2
        );

        var contactSpecs = new[]
        {
            (
                Id: directorContactId,
                PersonPartyId: DevSeedConstants.ScripeDemoDirectorPartyId,
                AccountId: clubAccountId,
                Title: "Chief Commercial Officer",
                Department: "Executive Management",
                OwnerId: adminUserId,
                Notes: "Executive sponsor for multi-branch SCRIPE platform adoption."
            ),
            (
                Id: opsLeadContactId,
                PersonPartyId: DevSeedConstants.ScripeDemoOpsLeadPartyId,
                AccountId: fedAccountId,
                Title: "Director of Federation Operations",
                Department: "Tournament & Venue Network",
                OwnerId: DevSeedConstants.ScripeCrmSalesRepAdminId,
                Notes: "Primary operational evaluator for nationwide court scheduling rollout."
            ),
        };

        foreach (var spec in contactSpecs)
        {
            if (
                await context
                    .ContactPartyRefs.IgnoreQueryFilters()
                    .AnyAsync(c => c.Id == spec.Id, ct)
            )
            {
                continue;
            }

            await context.ContactPartyRefs.AddAsync(
                new CrmContactPartyRef
                {
                    Id = spec.Id,
                    TenantId = tenantId,
                    PersonPartyId = spec.PersonPartyId,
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

            await context.PartyCorrelations.AddAsync(
                new CrmPartyOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "ContactPartyRef",
                    CrmEntityId = spec.Id,
                    PartyId = spec.PersonPartyId,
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
