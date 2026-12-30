using Contacts.Domain.Enums;
using Core.Infrastructure.Architecture;
using Microsoft.Extensions.Logging;

namespace Contacts.Infrastructure.Persistence.Seeding;

/// <summary>
/// SCRIPE internal tenant showcase organization and contact contact seeding helpers for
/// <see cref="ContactsDevDataSeeder"/>.
/// </summary>
public partial class ContactsDevDataSeeder
{
    private static async Task SeedScripeDemoContactsAsync(
        ContactsDbContext context,
        Guid scripeTenantId,
        ILogger logger,
        CancellationToken ct
    )
    {
        await SeedContactOrganizationAsync(
            context,
            DevSeedConstants.GetScripeDemoClubOrgContactId(scripeTenantId),
            scripeTenantId,
            "Nile Sporting Ventures SAE / شركة النيل للاستثمار الرياضي",
            "Nile Sporting Ventures SAE",
            "EG-TAX-77889900",
            "procurement@nilesports-ventures.example",
            "+20227350100",
            [(scripeTenantId, ContactRoleType.Customer), (scripeTenantId, ContactRoleType.Partner)],
            ct
        );

        await SeedContactOrganizationAsync(
            context,
            DevSeedConstants.GetScripeDemoFederationOrgContactId(scripeTenantId),
            scripeTenantId,
            "Egyptian Federation of Padel & Academies / الاتحاد المصري للبادل والأكاديميات",
            "Egyptian Federation of Padel and Academies",
            "EG-FED-11223344",
            "operations@egpadel-fed.example",
            "+20224010200",
            [(scripeTenantId, ContactRoleType.Customer), (scripeTenantId, ContactRoleType.Booker)],
            ct
        );

        await SeedContactOrganizationAsync(
            context,
            DevSeedConstants.GetScripeDemoAcademyOrgContactId(scripeTenantId),
            scripeTenantId,
            "Pyramids Sports Academy / أكاديمية الأهرام الرياضية",
            "Pyramids Sports Academy LLC",
            "EG-TAX-55667788",
            "enterprise@pyramidsacademy.example",
            "+20238200300",
            [(scripeTenantId, ContactRoleType.Customer), (scripeTenantId, ContactRoleType.Partner)],
            ct
        );

        await SeedContactOrganizationAsync(
            context,
            DevSeedConstants.GetScripeDemoResortOrgContactId(scripeTenantId),
            scripeTenantId,
            "Red Sea Resorts & Hospitality / منتجعات البحر الأحمر والضيافة",
            "Red Sea Resorts and Hospitality SAE",
            "EG-TAX-66778899",
            "sports@redsearesorts.example",
            "+20653540400",
            [(scripeTenantId, ContactRoleType.Customer), (scripeTenantId, ContactRoleType.Booker)],
            ct
        );

        await SeedContactOrganizationAsync(
            context,
            DevSeedConstants.GetScripeDemoHeritageClubOrgContactId(scripeTenantId),
            scripeTenantId,
            "Gezira Heritage Club / نادي الجزيرة التراثي",
            "Gezira Heritage Sporting Club",
            "EG-TAX-88990011",
            "it@geziraheritage.example",
            "+20227360500",
            [(scripeTenantId, ContactRoleType.Customer), (scripeTenantId, ContactRoleType.Partner)],
            ct
        );

        await SeedContactOrganizationAsync(
            context,
            DevSeedConstants.GetScripeDemoDeltaGymOrgContactId(scripeTenantId),
            scripeTenantId,
            "Delta Regional Gym Franchise / سلسلة أندية الدلتا الرياضية",
            "Delta Regional Fitness Franchise LLC",
            "EG-TAX-99001122",
            "procurement@deltagym.example",
            "+20502210600",
            [(scripeTenantId, ContactRoleType.Customer)],
            ct
        );

        await SeedContactPersonAsync(
            context,
            DevSeedConstants.GetScripeDemoDirectorContactId(scripeTenantId),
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
                (scripeTenantId, ContactRoleType.Customer),
                (scripeTenantId, ContactRoleType.Booker),
                (scripeTenantId, ContactRoleType.Payer),
            ],
            ct
        );

        await SeedContactPersonAsync(
            context,
            DevSeedConstants.GetScripeDemoOpsLeadContactId(scripeTenantId),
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
                (scripeTenantId, ContactRoleType.Customer),
                (scripeTenantId, ContactRoleType.Booker),
            ],
            ct
        );

        await SeedContactPersonAsync(
            context,
            DevSeedConstants.GetScripeDemoCoachContactId(scripeTenantId),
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
                (scripeTenantId, ContactRoleType.Customer),
                (scripeTenantId, ContactRoleType.Partner),
            ],
            ct
        );

        logger.LogInformation("Seeded SCRIPE internal showcase organizations and contact contacts");
    }
}
