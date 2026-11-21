using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Microsoft.Extensions.Logging;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Infrastructure.Persistence.Seeding;

/// <summary>
/// SCRIPE internal tenant showcase organization and contact party seeding helpers for
/// <see cref="PartyKernelDevDataSeeder"/>.
/// </summary>
public partial class PartyKernelDevDataSeeder
{
    private static async Task SeedScripeDemoPartiesAsync(
        PartyKernelDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var scripeTenantId = InternalTenantConstants.ScripeTenantId;

        await SeedPartyOrganizationAsync(
            context,
            DevSeedConstants.ScripeDemoClubOrgPartyId,
            scripeTenantId,
            "Nile Sporting Ventures SAE / شركة النيل للاستثمار الرياضي",
            "Nile Sporting Ventures SAE",
            "EG-TAX-77889900",
            "procurement@nilesports-ventures.example",
            "+20227350100",
            [
                (scripeTenantId, PartyRoleType.Customer),
                (scripeTenantId, PartyRoleType.Partner),
            ],
            ct
        );

        await SeedPartyOrganizationAsync(
            context,
            DevSeedConstants.ScripeDemoFederationOrgPartyId,
            scripeTenantId,
            "Egyptian Federation of Padel & Academies / الاتحاد المصري للبادل والأكاديميات",
            "Egyptian Federation of Padel and Academies",
            "EG-FED-11223344",
            "operations@egpadel-fed.example",
            "+20224010200",
            [
                (scripeTenantId, PartyRoleType.Customer),
                (scripeTenantId, PartyRoleType.Booker),
            ],
            ct
        );

        await SeedPartyOrganizationAsync(
            context,
            DevSeedConstants.ScripeDemoAcademyOrgPartyId,
            scripeTenantId,
            "Pyramids Sports Academy / أكاديمية الأهرام الرياضية",
            "Pyramids Sports Academy LLC",
            "EG-TAX-55667788",
            "enterprise@pyramidsacademy.example",
            "+20238200300",
            [
                (scripeTenantId, PartyRoleType.Customer),
                (scripeTenantId, PartyRoleType.Partner),
            ],
            ct
        );

        await SeedPartyOrganizationAsync(
            context,
            DevSeedConstants.ScripeDemoResortOrgPartyId,
            scripeTenantId,
            "Red Sea Resorts & Hospitality / منتجعات البحر الأحمر والضيافة",
            "Red Sea Resorts and Hospitality SAE",
            "EG-TAX-66778899",
            "sports@redsearesorts.example",
            "+20653540400",
            [
                (scripeTenantId, PartyRoleType.Customer),
                (scripeTenantId, PartyRoleType.Booker),
            ],
            ct
        );

        await SeedPartyOrganizationAsync(
            context,
            DevSeedConstants.ScripeDemoHeritageClubOrgPartyId,
            scripeTenantId,
            "Gezira Heritage Club / نادي الجزيرة التراثي",
            "Gezira Heritage Sporting Club",
            "EG-TAX-88990011",
            "it@geziraheritage.example",
            "+20227360500",
            [
                (scripeTenantId, PartyRoleType.Customer),
                (scripeTenantId, PartyRoleType.Partner),
            ],
            ct
        );

        await SeedPartyOrganizationAsync(
            context,
            DevSeedConstants.ScripeDemoDeltaGymOrgPartyId,
            scripeTenantId,
            "Delta Regional Gym Franchise / سلسلة أندية الدلتا الرياضية",
            "Delta Regional Fitness Franchise LLC",
            "EG-TAX-99001122",
            "procurement@deltagym.example",
            "+20502210600",
            [(scripeTenantId, PartyRoleType.Customer)],
            ct
        );

        await SeedPartyPersonAsync(
            context,
            DevSeedConstants.ScripeDemoDirectorPartyId,
            scripeTenantId,
            "Khaled El-Masry / خالد المصري",
            "Khaled",
            "El-Masry",
            new DateTime(1983, 7, 12, 0, 0, 0, DateTimeKind.Utc),
            isMinor: false,
            phone: "+201022334455",
            email: "khaled.masry@nilesports-ventures.example",
            roles:
            [
                (scripeTenantId, PartyRoleType.Customer),
                (scripeTenantId, PartyRoleType.Booker),
                (scripeTenantId, PartyRoleType.Payer),
            ],
            ct
        );

        await SeedPartyPersonAsync(
            context,
            DevSeedConstants.ScripeDemoOpsLeadPartyId,
            scripeTenantId,
            "Salma Abdel-Aziz / سلمى عبد العزيز",
            "Salma",
            "Abdel-Aziz",
            new DateTime(1990, 2, 18, 0, 0, 0, DateTimeKind.Utc),
            isMinor: false,
            phone: "+201066778899",
            email: "salma.aziz@egpadel-fed.example",
            roles:
            [
                (scripeTenantId, PartyRoleType.Customer),
                (scripeTenantId, PartyRoleType.Booker),
            ],
            ct
        );

        await SeedPartyPersonAsync(
            context,
            DevSeedConstants.ScripeDemoCoachPartyId,
            scripeTenantId,
            "Coach Hazem Farag / كابتن حازم فرج",
            "Hazem",
            "Farag",
            new DateTime(1987, 10, 5, 0, 0, 0, DateTimeKind.Utc),
            isMinor: false,
            phone: "+201055443322",
            email: "hazem.farag@scripe-demo.example",
            roles:
            [
                (scripeTenantId, PartyRoleType.Customer),
                (scripeTenantId, PartyRoleType.Partner),
            ],
            ct
        );

        logger.LogInformation("Seeded SCRIPE internal showcase organizations and contact parties");
    }
}
