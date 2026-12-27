using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Contacts.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for Contacts module.
/// Seeds multicultural individuals, organizations, verified contact points, relationships,
/// and cross-tenant shared contacts (e.g., coaches, physios, and vendors active across clubs),
/// plus SCRIPE internal showcase demo organizations and stakeholder contacts.
/// </summary>
public partial class ContactsDevDataSeeder : IModuleDevDataSeeder
{
    /// <summary>Gets the owning module name for this development data seeder.</summary>
    public string ModuleName => "Contacts";

    /// <summary>Gets the deterministic execution order for this development data seeder.</summary>
    public int Order => 40;

    /// <summary>
    /// Seeds deterministic multi-tenant Contacts records and SCRIPE internal demo contacts.
    /// </summary>
    /// <param name="serviceProvider">The root application service provider.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous development seeding operation.</returns>
    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("ContactsDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ContactsDbContext>();

        // ═════════════════════════════════════════════════════════════════════
        // 1. CROSS-TENANT SHARED CONTACTS (Athletes, Coaches, Physios, Vendors)
        // ═════════════════════════════════════════════════════════════════════

        // Shared Coach: Captain Tarek El-Sayed (Ahly + City FC)
        await SeedContactPersonAsync(
            context,
            DevSeedConstants.CoachTarekContactId,
            DevSeedConstants.AhlyTenantId,
            "Captain Tarek El-Sayed / كابتن طارق السيد",
            "Tarek",
            "El-Sayed",
            new DateTime(1980, 5, 15, 0, 0, 0, DateTimeKind.Utc),
            isMinor: false,
            phone: "+201001122334",
            email: "tarek.coach@scripe-dev.local",
            roles:
            [
                (DevSeedConstants.AhlyTenantId, ContactRoleType.Customer),
                (DevSeedConstants.CityTenantId, ContactRoleType.Partner),
            ],
            ct
        );

        // Shared Physio: Dr. Sarah Jenkins (Falcon + Apex)
        await SeedContactPersonAsync(
            context,
            DevSeedConstants.PhysioSarahContactId,
            DevSeedConstants.FalconTenantId,
            "Dr. Sarah Jenkins / د. سارة جينكينز",
            "Sarah",
            "Jenkins",
            new DateTime(1985, 9, 20, 0, 0, 0, DateTimeKind.Utc),
            isMinor: false,
            phone: "+971501122334",
            email: "sarah.physio@scripe-dev.local",
            roles:
            [
                (DevSeedConstants.FalconTenantId, ContactRoleType.Partner),
                (DevSeedConstants.ApexTenantId, ContactRoleType.Partner),
            ],
            ct
        );

        // Shared Parent: Farouk Abdel-Rahman (Ahly + Falcon)
        await SeedContactPersonAsync(
            context,
            DevSeedConstants.ParentFaroukContactId,
            DevSeedConstants.AhlyTenantId,
            "Farouk Abdel-Rahman / فاروق عبد الرحمن",
            "Farouk",
            "Abdel-Rahman",
            new DateTime(1975, 11, 2, 0, 0, 0, DateTimeKind.Utc),
            isMinor: false,
            phone: "+201088776655",
            email: "farouk.parent@scripe-dev.local",
            roles:
            [
                (DevSeedConstants.AhlyTenantId, ContactRoleType.Booker),
                (DevSeedConstants.AhlyTenantId, ContactRoleType.Payer),
                (DevSeedConstants.FalconTenantId, ContactRoleType.Booker),
            ],
            ct
        );

        // Shared Youth Athlete: Omar Farouk (Ahly + Falcon)
        await SeedContactPersonAsync(
            context,
            DevSeedConstants.AthleteOmarContactId,
            DevSeedConstants.AhlyTenantId,
            "Omar Farouk / عمر فاروق",
            "Omar",
            "Farouk",
            new DateTime(2008, 3, 10, 0, 0, 0, DateTimeKind.Utc),
            isMinor: true,
            phone: "+201099887766",
            email: "omar.athlete@scripe-dev.local",
            roles:
            [
                (DevSeedConstants.AhlyTenantId, ContactRoleType.Customer),
                (DevSeedConstants.FalconTenantId, ContactRoleType.Customer),
            ],
            ct
        );

        // Shared Vendor Organization: ProSport Equipment LLC (Ahly + City FC)
        await SeedContactOrganizationAsync(
            context,
            DevSeedConstants.VendorProSportContactId,
            DevSeedConstants.AhlyTenantId,
            "ProSport Equipment LLC / شركة بروسبورت الدولية للمعدات",
            "ProSport International Gear LLC",
            "EGY-TAX-998811",
            "sales@prosport-gear.example",
            "+20227950000",
            [
                (DevSeedConstants.AhlyTenantId, ContactRoleType.Vendor),
                (DevSeedConstants.CityTenantId, ContactRoleType.Vendor),
            ],
            ct
        );

        // Arab Contractors FC Flagship Coaches (Ahmed Hassan, Omar, Karim, Tarek)
        await SeedContactPersonAsync(
            context,
            DevSeedConstants.AcfcCoachAhmedHassanContactId,
            DevSeedConstants.ArabContractorsTenantId,
            "Coach Ahmed Hassan / كابتن أحمد حسن",
            "Ahmed",
            "Hassan",
            new DateTime(1975, 5, 2, 0, 0, 0, DateTimeKind.Utc),
            isMinor: false,
            phone: "+201100000001",
            email: "ahmed.hassan@acfc-dev.local",
            roles:
            [
                (DevSeedConstants.ArabContractorsTenantId, ContactRoleType.Partner),
                (DevSeedConstants.ArabContractorsTenantId, ContactRoleType.Booker),
            ],
            ct
        );

        await SeedContactPersonAsync(
            context,
            DevSeedConstants.AcfcCoachOmarContactId,
            DevSeedConstants.ArabContractorsTenantId,
            "Coach Omar Gamal / كابتن عمر جمال",
            "Omar",
            "Gamal",
            new DateTime(1982, 9, 16, 0, 0, 0, DateTimeKind.Utc),
            isMinor: false,
            phone: "+201100000002",
            email: "omar.gamal@acfc-dev.local",
            roles:
            [
                (DevSeedConstants.ArabContractorsTenantId, ContactRoleType.Partner),
                (DevSeedConstants.ArabContractorsTenantId, ContactRoleType.Booker),
            ],
            ct
        );

        await SeedContactPersonAsync(
            context,
            DevSeedConstants.AcfcCoachKarimContactId,
            DevSeedConstants.ArabContractorsTenantId,
            "Coach Karim Mustafa / كابتن كريم مصطفى",
            "Karim",
            "Mustafa",
            new DateTime(1986, 4, 11, 0, 0, 0, DateTimeKind.Utc),
            isMinor: false,
            phone: "+201100000003",
            email: "karim.mustafa@acfc-dev.local",
            roles:
            [
                (DevSeedConstants.ArabContractorsTenantId, ContactRoleType.Partner),
                (DevSeedConstants.ArabContractorsTenantId, ContactRoleType.Booker),
            ],
            ct
        );

        await SeedContactPersonAsync(
            context,
            DevSeedConstants.AcfcCoachTarekContactId,
            DevSeedConstants.ArabContractorsTenantId,
            "Coach Tarek El-Ashry / كابتن طارق العشري",
            "Tarek",
            "El-Ashry",
            new DateTime(1970, 11, 20, 0, 0, 0, DateTimeKind.Utc),
            isMinor: false,
            phone: "+201100000004",
            email: "tarek.elashry@acfc-dev.local",
            roles:
            [
                (DevSeedConstants.ArabContractorsTenantId, ContactRoleType.Partner),
                (DevSeedConstants.ArabContractorsTenantId, ContactRoleType.Booker),
            ],
            ct
        );

        // ═════════════════════════════════════════════════════════════════════
        // 2. AL-AHLY SPORTING CLUB DIRECTORY (Cairo, Egypt)
        // ═════════════════════════════════════════════════════════════════════
        var ahlyPersons = new[]
        {
            new
            {
                ContactId = new Guid("3a4b5c6d-7e8f-4011-9223-a1b2c3d4e5f6"),
                Display = "President Mahmoud El-Khatib / محمود الخطيب",
                Given = "Mahmoud",
                Family = "El-Khatib",
                Dob = new DateTime(1954, 10, 30, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+201000001907",
                Email = "president@alahlyegypt.example",
                Roles = new[] { ContactRoleType.Partner, ContactRoleType.Booker },
            },
            new
            {
                ContactId = new Guid("5b6c7d8e-9f01-4122-8334-b2c3d4e5f6a7"),
                Display = "Mohamed El-Shenawy / محمد الشناوي",
                Given = "Mohamed",
                Family = "El-Shenawy",
                Dob = new DateTime(1988, 12, 18, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+201001110001",
                Email = "m.shenawy@alahlyegypt.example",
                Roles = new[] { ContactRoleType.Customer },
            },
            new
            {
                ContactId = new Guid("7c8d9e0f-1a23-4233-9445-c3d4e5f6a7b8"),
                Display = "Emam Ashour / إمام عاشور",
                Given = "Emam",
                Family = "Ashour",
                Dob = new DateTime(1998, 2, 20, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+201001110002",
                Email = "e.ashour@alahlyegypt.example",
                Roles = new[] { ContactRoleType.Customer },
            },
            new
            {
                ContactId = new Guid("9d0e1f2a-3b45-4344-8556-d4e5f6a7b8c9"),
                Display = "Marcel Koller / مارسيل كولر",
                Given = "Marcel",
                Family = "Koller",
                Dob = new DateTime(1960, 11, 11, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+201002220001",
                Email = "m.koller@alahlyegypt.example",
                Roles = new[] { ContactRoleType.Customer, ContactRoleType.Partner },
            },
            new
            {
                ContactId = new Guid("0a1b2c3d-4e5f-4455-8667-e5f6a7b8c9d0"),
                Display = "Dr. Ahmed Gaballah / د. أحمد جاب الله",
                Given = "Ahmed",
                Family = "Gaballah",
                Dob = new DateTime(1982, 4, 12, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+201003330001",
                Email = "medical@alahlyegypt.example",
                Roles = new[] { ContactRoleType.Partner },
            },
            new
            {
                ContactId = new Guid("1b2c3d4e-5f60-4566-9778-f6a7b8c9d0e1"),
                Display = "Counsel Hany Soliman / المستشار هاني سليمان",
                Given = "Hany",
                Family = "Soliman",
                Dob = new DateTime(1978, 7, 14, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+201005550001",
                Email = "hany.soliman@legal-cairo.example",
                Roles = new[] { ContactRoleType.Booker, ContactRoleType.Payer },
            },
            new
            {
                ContactId = new Guid("2c3d4e5f-6a71-4677-8889-a7b8c9d0e1f2"),
                Display = "Youssef Hany Soliman / يوسف هاني سليمان",
                Given = "Youssef",
                Family = "Soliman",
                Dob = new DateTime(2011, 6, 15, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = true,
                Phone = "+201005550002",
                Email = "youssef.soliman@example.com",
                Roles = new[] { ContactRoleType.Customer },
            },
            new
            {
                ContactId = new Guid("3d4e5f6a-7b82-4788-9990-b8c9d0e1f2a3"),
                Display = "Nouran Gohar / نوران جوهر",
                Given = "Nouran",
                Family = "Gohar",
                Dob = new DateTime(1997, 9, 30, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+201008880001",
                Email = "nouran.gohar@squash-egypt.example",
                Roles = new[] { ContactRoleType.Customer },
            },
        };

        foreach (var p in ahlyPersons)
        {
            await SeedContactPersonAsync(
                context,
                p.ContactId,
                DevSeedConstants.AhlyTenantId,
                p.Display,
                p.Given,
                p.Family,
                p.Dob,
                p.IsMinor,
                p.Phone,
                p.Email,
                p.Roles.Select(r => (DevSeedConstants.AhlyTenantId, r)).ToArray(),
                ct
            );
        }

        // Ahly Organizations
        await SeedContactOrganizationAsync(
            context,
            new Guid("4e5f6a7b-8c93-4899-8001-c9d0e1f2a3b4"),
            DevSeedConstants.AhlyTenantId,
            "Telecom Egypt (WE) / الشركة المصرية للاتصالات",
            "Telecom Egypt SAE",
            "EG-TAX-100200300",
            "sponsorship@te.eg",
            "+20231310000",
            [(DevSeedConstants.AhlyTenantId, ContactRoleType.Partner)],
            ct
        );

        await SeedContactOrganizationAsync(
            context,
            new Guid("5f6a7b8c-9d04-4900-9112-d0e1f2a3b4c5"),
            DevSeedConstants.AhlyTenantId,
            "FABMISR Bank / بنك أبوظبي الأول مصر",
            "First Abu Dhabi Bank Misr SAE",
            "EG-TAX-400500600",
            "corporate@fabmisr.com.eg",
            "+20227980000",
            [(DevSeedConstants.AhlyTenantId, ContactRoleType.Partner)],
            ct
        );

        // ═════════════════════════════════════════════════════════════════════
        // 3. MANCHESTER CITY FC GROUNDS DIRECTORY (Manchester, UK)
        // ═════════════════════════════════════════════════════════════════════
        var cityPersons = new[]
        {
            new
            {
                ContactId = new Guid("6a7b8c9d-0e15-4011-8223-e1f2a3b4c5d6"),
                Display = "Kevin De Bruyne",
                Given = "Kevin",
                Family = "De Bruyne",
                Dob = new DateTime(1991, 6, 28, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+447911999001",
                Email = "kdb@cityfootball.example",
                Roles = new[] { ContactRoleType.Customer },
            },
            new
            {
                ContactId = new Guid("7b8c9d0e-1f26-4122-9334-f2a3b4c5d6e7"),
                Display = "Erling Haaland",
                Given = "Erling",
                Family = "Haaland",
                Dob = new DateTime(2000, 7, 21, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+447911999002",
                Email = "e.haaland@cityfootball.example",
                Roles = new[] { ContactRoleType.Customer },
            },
            new
            {
                ContactId = new Guid("8c9d0e1f-2a37-4233-8445-a3b4c5d6e7f8"),
                Display = "Pep Guardiola",
                Given = "Pep",
                Family = "Guardiola",
                Dob = new DateTime(1971, 1, 18, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+447911999010",
                Email = "pep@cityfootball.example",
                Roles = new[] { ContactRoleType.Customer, ContactRoleType.Partner },
            },
            new
            {
                ContactId = new Guid("9d0e1f2a-3b48-4344-9556-b4c5d6e7f8a9"),
                Display = "Marcus Walker",
                Given = "Marcus",
                Family = "Walker",
                Dob = new DateTime(1979, 8, 11, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+447911999050",
                Email = "marcus.walker@example.co.uk",
                Roles = new[] { ContactRoleType.Booker, ContactRoleType.Payer },
            },
            new
            {
                ContactId = new Guid("0e1f2a3b-4c59-4455-8667-c5d6e7f8a9b0"),
                Display = "Leo Walker",
                Given = "Leo",
                Family = "Walker",
                Dob = new DateTime(2012, 4, 18, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = true,
                Phone = "+447911999051",
                Email = "leo.walker@example.co.uk",
                Roles = new[] { ContactRoleType.Customer },
            },
        };

        foreach (var p in cityPersons)
        {
            await SeedContactPersonAsync(
                context,
                p.ContactId,
                DevSeedConstants.CityTenantId,
                p.Display,
                p.Given,
                p.Family,
                p.Dob,
                p.IsMinor,
                p.Phone,
                p.Email,
                p.Roles.Select(r => (DevSeedConstants.CityTenantId, r)).ToArray(),
                ct
            );
        }

        await SeedContactOrganizationAsync(
            context,
            new Guid("1f2a3b4c-5d60-4566-9778-d6e7f8a9b0c1"),
            DevSeedConstants.CityTenantId,
            "Etihad Airways PJSC",
            "Etihad Aviation Group",
            "GB-VAT-99228811",
            "partnerships@etihad.ae",
            "+441618880000",
            [
                (DevSeedConstants.CityTenantId, ContactRoleType.Partner),
                (DevSeedConstants.CityTenantId, ContactRoleType.Booker),
            ],
            ct
        );

        // ═════════════════════════════════════════════════════════════════════
        // 4. DESERT FALCONS CLUB DIRECTORY (Dubai, UAE)
        // ═════════════════════════════════════════════════════════════════════
        await SeedContactPersonAsync(
            context,
            DevSeedConstants.CoachKarimContactId,
            DevSeedConstants.FalconTenantId,
            "Coach Karim Mostafa / كريم مصطفى - مدرب البادل",
            "Karim",
            "Mostafa",
            new DateTime(1992, 8, 14, 0, 0, 0, DateTimeKind.Utc),
            isMinor: false,
            phone: "+971523344556",
            email: "karim.padel@scripe-dev.local",
            roles:
            [
                (DevSeedConstants.FalconTenantId, ContactRoleType.Customer),
                (DevSeedConstants.FalconTenantId, ContactRoleType.Partner),
            ],
            ct
        );

        var falconPersons = new[]
        {
            new
            {
                ContactId = new Guid("2a3b4c5d-6e71-4677-8889-e7f8a9b0c1d2"),
                Display = "H.E. Rashid Al-Nuaimi / الشيخ راشد النعيمي",
                Given = "Rashid",
                Family = "Al-Nuaimi",
                Dob = new DateTime(1980, 1, 15, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+971501110001",
                Email = "rashid.nuaimi@falconsports.example",
                Roles = new[]
                {
                    ContactRoleType.Customer,
                    ContactRoleType.Booker,
                    ContactRoleType.Payer,
                },
            },
            new
            {
                ContactId = new Guid("3b4c5d6e-7f82-4788-9990-f8a9b0c1d2e3"),
                Display = "Fernando Belasteguín / فرناندو بيلا",
                Given = "Fernando",
                Family = "Belasteguín",
                Dob = new DateTime(1979, 5, 19, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+971502220001",
                Email = "bela.padel@example.com",
                Roles = new[] { ContactRoleType.Customer, ContactRoleType.Partner },
            },
            new
            {
                ContactId = new Guid("4c5d6e7f-8a93-4899-8001-a9b0c1d2e3f4"),
                Display = "Paula Josemaría / باولا خوسيماريا",
                Given = "Paula",
                Family = "Josemaría",
                Dob = new DateTime(1996, 10, 31, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+971502220002",
                Email = "paula.padel@example.com",
                Roles = new[] { ContactRoleType.Customer },
            },
            new
            {
                ContactId = new Guid("5d6e7f8a-9b04-4900-9112-b0c1d2e3f4a5"),
                Display = "Mariam Al-Maktoum / مريم المكتوم",
                Given = "Mariam",
                Family = "Al-Maktoum",
                Dob = new DateTime(1995, 12, 4, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+971504440001",
                Email = "mariam.m@example.ae",
                Roles = new[] { ContactRoleType.Customer },
            },
        };

        foreach (var p in falconPersons)
        {
            await SeedContactPersonAsync(
                context,
                p.ContactId,
                DevSeedConstants.FalconTenantId,
                p.Display,
                p.Given,
                p.Family,
                p.Dob,
                p.IsMinor,
                p.Phone,
                p.Email,
                p.Roles.Select(r => (DevSeedConstants.FalconTenantId, r)).ToArray(),
                ct
            );
        }

        await SeedContactOrganizationAsync(
            context,
            new Guid("6e7f8a9b-0c15-4011-8223-c1d2e3f4a5b6"),
            DevSeedConstants.FalconTenantId,
            "Emirates NBD PJSC / بنك الإمارات دبي الوطني",
            "Emirates NBD Banking Group PJSC",
            "AE-TRN-100200300400003",
            "corporate@emiratesnbd.com",
            "+97143160000",
            [(DevSeedConstants.FalconTenantId, ContactRoleType.Partner)],
            ct
        );

        await SeedContactOrganizationAsync(
            context,
            new Guid("7f8a9b0c-1d26-4122-9334-d2e3f4a5b6c7"),
            DevSeedConstants.FalconTenantId,
            "Vision Padel Courts International",
            "Vision Padel Construct SL",
            "ES-B99228833",
            "info@visionpadel.com",
            "+34912345678",
            [(DevSeedConstants.FalconTenantId, ContactRoleType.Vendor)],
            ct
        );

        // ═════════════════════════════════════════════════════════════════════
        // 5. APEX CHAMPIONS CENTER DIRECTORY (USA)
        // ═════════════════════════════════════════════════════════════════════
        var apexPersons = new[]
        {
            new
            {
                ContactId = new Guid("8a9b0c1d-2e37-4233-8445-e3f4a5b6c7d8"),
                Display = "Coach Bob Bowman-Clarke",
                Given = "Bob",
                Family = "Bowman-Clarke",
                Dob = new DateTime(1965, 4, 6, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+15125550201",
                Email = "bob.coach@apexchampions.example",
                Roles = new[] { ContactRoleType.Customer, ContactRoleType.Partner },
            },
            new
            {
                ContactId = new Guid("9b0c1d2e-3f48-4344-9556-f4a5b6c7d8e9"),
                Display = "Michael Foster",
                Given = "Michael",
                Family = "Foster",
                Dob = new DateTime(1999, 8, 15, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+15125550202",
                Email = "michael.foster@swimfast.example",
                Roles = new[] { ContactRoleType.Customer },
            },
            new
            {
                ContactId = new Guid("0c1d2e3f-4a59-4455-8667-a5b6c7d8e9f0"),
                Display = "Katie Ledecky-Smith",
                Given = "Katie",
                Family = "Ledecky-Smith",
                Dob = new DateTime(1997, 3, 17, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+15125550203",
                Email = "katie.ledecky@swimfast.example",
                Roles = new[] { ContactRoleType.Customer },
            },
            new
            {
                ContactId = new Guid("1d2e3f4a-5b60-4566-9778-b6c7d8e9f0a1"),
                Display = "Sarah Connor",
                Given = "Sarah",
                Family = "Connor",
                Dob = new DateTime(1981, 5, 10, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+15125550205",
                Email = "sarah.connor@example.com",
                Roles = new[] { ContactRoleType.Booker, ContactRoleType.Payer },
            },
            new
            {
                ContactId = new Guid("2e3f4a5b-6c71-4677-8889-c7d8e9f0a1b2"),
                Display = "John Connor",
                Given = "John",
                Family = "Connor",
                Dob = new DateTime(2009, 2, 28, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = true,
                Phone = "+15125550206",
                Email = "john.connor@example.com",
                Roles = new[] { ContactRoleType.Customer },
            },
        };

        foreach (var p in apexPersons)
        {
            await SeedContactPersonAsync(
                context,
                p.ContactId,
                DevSeedConstants.ApexTenantId,
                p.Display,
                p.Given,
                p.Family,
                p.Dob,
                p.IsMinor,
                p.Phone,
                p.Email,
                p.Roles.Select(r => (DevSeedConstants.ApexTenantId, r)).ToArray(),
                ct
            );
        }

        await SeedContactOrganizationAsync(
            context,
            new Guid("3f4a5b6c-7d82-4788-9990-d8e9f0a1b2c3"),
            DevSeedConstants.ApexTenantId,
            "Speedo USA Aquatics",
            "Speedo North America Inc",
            "US-EIN-95-1234567",
            "team.sales@speedousa.example",
            "+18005557946",
            [
                (DevSeedConstants.ApexTenantId, ContactRoleType.Vendor),
                (DevSeedConstants.ApexTenantId, ContactRoleType.Partner),
            ],
            ct
        );

        // ═════════════════════════════════════════════════════════════════════
        // 6. ALEXANDRIA COMMUNITY SPORTS DIRECTORY (Alexandria, Egypt)
        // ═════════════════════════════════════════════════════════════════════
        var commPersons = new[]
        {
            new
            {
                ContactId = new Guid("4a5b6c7d-8e93-4899-8001-e9f0a1b2c3d4"),
                Display = "Captain Essam El-Hadary / كابتن عصام الحضري",
                Given = "Essam",
                Family = "El-Hadary",
                Dob = new DateTime(1973, 1, 15, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+201200000001",
                Email = "elhadary@alexsports.example",
                Roles = new[] { ContactRoleType.Customer, ContactRoleType.Partner },
            },
            new
            {
                ContactId = new Guid("5b6c7d8e-9f04-4900-9112-f0a1b2c3d4e5"),
                Display = "Mostafa Gamal / مصطفى جمال",
                Given = "Mostafa",
                Family = "Gamal",
                Dob = new DateTime(1996, 5, 18, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+201200000002",
                Email = "mostafa.gamal@alexsports.example",
                Roles = new[] { ContactRoleType.Customer, ContactRoleType.Booker },
            },
            new
            {
                ContactId = new Guid("6c7d8e9f-0a15-4011-8223-a1b2c3d4e5f6"),
                Display = "Dr. Kareem Said / د. كريم سعيد",
                Given = "Kareem",
                Family = "Said",
                Dob = new DateTime(1976, 4, 3, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+201200000005",
                Email = "dr.kareem@alexhealth.example",
                Roles = new[] { ContactRoleType.Booker, ContactRoleType.Payer },
            },
            new
            {
                ContactId = new Guid("7d8e9f0a-1b26-4122-9334-b2c3d4e5f6a7"),
                Display = "Nour Said / نور سعيد",
                Given = "Nour",
                Family = "Said",
                Dob = new DateTime(2010, 12, 5, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = true,
                Phone = "+201200000004",
                Email = "nour.said@example.com",
                Roles = new[] { ContactRoleType.Customer },
            },
        };

        foreach (var p in commPersons)
        {
            await SeedContactPersonAsync(
                context,
                p.ContactId,
                DevSeedConstants.CommunityTenantId,
                p.Display,
                p.Given,
                p.Family,
                p.Dob,
                p.IsMinor,
                p.Phone,
                p.Email,
                p.Roles.Select(r => (DevSeedConstants.CommunityTenantId, r)).ToArray(),
                ct
            );
        }

        await SeedContactOrganizationAsync(
            context,
            new Guid("8e9f0a1b-2c37-4233-8445-c3d4e5f6a7b8"),
            DevSeedConstants.CommunityTenantId,
            "Alexandria Sports Foundation / مؤسسة الإسكندرية للرياضة والتنمية",
            "Alexandria Youth & Sports NGO",
            "EG-NGO-551122",
            "info@alexfoundation.example",
            "+2034800000",
            [
                (DevSeedConstants.CommunityTenantId, ContactRoleType.AcademyOrganization),
                (DevSeedConstants.CommunityTenantId, ContactRoleType.Partner),
            ],
            ct
        );

        // ═════════════════════════════════════════════════════════════════════
        // 7. GUARDIAN & RELATIONSHIPS SEEDING
        // ═════════════════════════════════════════════════════════════════════
        var relationships = new[]
        {
            // Farouk Abdel-Rahman -> Omar Farouk (Ahly)
            (
                DevSeedConstants.AhlyTenantId,
                DevSeedConstants.ParentFaroukContactId,
                DevSeedConstants.AthleteOmarContactId,
                ContactRelationshipType.Guardian,
                new DateTime(2008, 3, 10, 0, 0, 0, DateTimeKind.Utc)
            ),
            // Hany Soliman -> Youssef Soliman (Ahly)
            (
                DevSeedConstants.AhlyTenantId,
                new Guid("1b2c3d4e-5f60-4566-9778-f6a7b8c9d0e1"),
                new Guid("2c3d4e5f-6a71-4677-8889-a7b8c9d0e1f2"),
                ContactRelationshipType.Guardian,
                new DateTime(2011, 6, 15, 0, 0, 0, DateTimeKind.Utc)
            ),
            // Marcus Walker -> Leo Walker (City)
            (
                DevSeedConstants.CityTenantId,
                new Guid("9d0e1f2a-3b48-4344-9556-b4c5d6e7f8a9"),
                new Guid("0e1f2a3b-4c59-4455-8667-c5d6e7f8a9b0"),
                ContactRelationshipType.Guardian,
                new DateTime(2012, 4, 18, 0, 0, 0, DateTimeKind.Utc)
            ),
            // Sarah Connor -> John Connor (Apex)
            (
                DevSeedConstants.ApexTenantId,
                new Guid("1d2e3f4a-5b60-4566-9778-b6c7d8e9f0a1"),
                new Guid("2e3f4a5b-6c71-4677-8889-c7d8e9f0a1b2"),
                ContactRelationshipType.Guardian,
                new DateTime(2009, 2, 28, 0, 0, 0, DateTimeKind.Utc)
            ),
            // Kareem Said -> Nour Said (Community)
            (
                DevSeedConstants.CommunityTenantId,
                new Guid("6c7d8e9f-0a15-4011-8223-a1b2c3d4e5f6"),
                new Guid("7d8e9f0a-1b26-4122-9334-b2c3d4e5f6a7"),
                ContactRelationshipType.Guardian,
                new DateTime(2010, 12, 5, 0, 0, 0, DateTimeKind.Utc)
            ),
        };

        foreach (var rel in relationships)
        {
            if (
                !await context
                    .ContactRelationships.IgnoreQueryFilters()
                    .AnyAsync(
                        r =>
                            r.TenantId == rel.Item1
                            && r.SourceContactId == rel.Item2
                            && r.TargetContactId == rel.Item3,
                        ct
                    )
            )
            {
                await context.ContactRelationships.AddAsync(
                    new ContactRelationship
                    {
                        Id = Guid.NewGuid(),
                        TenantId = rel.Item1,
                        SourceContactId = rel.Item2,
                        TargetContactId = rel.Item3,
                        RelationshipType = rel.Item4,
                        ValidFrom = rel.Item5,
                        CreatedAt = DateTime.UtcNow.AddMonths(-12),
                    },
                    ct
                );
            }
        }
        await context.SaveChangesAsync(ct);

        // ═════════════════════════════════════════════════════════════════════
        // 8. EXPANDED MULTI-TENANT DIRECTORY (Hundreds of Contacts per Tenant)
        // ═════════════════════════════════════════════════════════════════════
        await SeedExpandedTenantContactsAsync(context, logger, ct);

        // ═════════════════════════════════════════════════════════════════════
        // 8.5. MERGE CANDIDATES (Duplicate detection demonstration)
        // ═════════════════════════════════════════════════════════════════════
        await SeedMergeCandidatesAsync(context, logger, ct);

        var tenantResolver = scope.ServiceProvider.GetService<ITenantInfoResolver>();
        var scripeTenant = tenantResolver is not null
            ? await tenantResolver.GetByCodeAsync(InternalTenantConstants.ScripeTenantCode, ct)
            : null;

        // ═════════════════════════════════════════════════════════════════════
        // 8.6. SCRIPE INTERNAL TENANT DEMO CONTACTS
        // ═════════════════════════════════════════════════════════════════════
        if (scripeTenant is not null)
        {
            await SeedScripeDemoContactsAsync(context, scripeTenant.Id, logger, ct);
        }
        else
        {
            logger.LogInformation(
                "Skipping SCRIPE demo Contacts records: internal tenant not resolved."
            );
        }

        // ═════════════════════════════════════════════════════════════════════
        // 9. RECOMPUTE & INITIALIZE CONTACT TENANT USAGE COUNTERS
        // ═════════════════════════════════════════════════════════════════════
        foreach (var tenantId in DevSeedConstants.AllTenantIds)
        {
            await UpsertContactTenantUsageAsync(context, tenantId, ct);
        }

        if (scripeTenant is not null)
        {
            await UpsertContactTenantUsageAsync(context, scripeTenant.Id, ct);
        }
        await context.SaveChangesAsync(ct);

        logger.LogInformation(
            "Contacts dev test data seeding completed successfully with massive multi-tenant directory ✅"
        );
    }

    private static async Task UpsertContactTenantUsageAsync(
        ContactsDbContext context,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var count = await context
            .Contacts.IgnoreQueryFilters()
            .CountAsync(p => p.TenantId == tenantId && !p.IsDeleted, ct);
        var usage = await context
            .ContactTenantUsages.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.TenantId == tenantId, ct);
        if (usage == null)
        {
            await context.ContactTenantUsages.AddAsync(
                ContactTenantUsage.Initialize(tenantId, count),
                ct
            );
        }
        else
        {
            context.Entry(usage).Property("Used").CurrentValue = count;
        }
    }

    private static async Task SeedContactPersonAsync(
        ContactsDbContext context,
        Guid contactId,
        Guid tenantId,
        string displayName,
        string givenName,
        string familyName,
        DateTime dob,
        bool isMinor,
        string phone,
        string email,
        (Guid TenantId, ContactRoleType Role)[] roles,
        CancellationToken ct
    )
    {
        var existing = await context
            .Contacts.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                p =>
                    p.Id == contactId
                    || (p.TenantId == tenantId && p.DisplayName == displayName && !p.IsDeleted),
                ct
            );
        if (existing != null)
            return;

        var contact = new Contact
        {
            Id = contactId,
            TenantId = tenantId,
            Type = ContactType.Person,
            DisplayName = displayName,
            CreatedAt = DateTime.UtcNow.AddMonths(-12),
        };
        await context.Contacts.AddAsync(contact, ct);

        var person = new PersonProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = contactId,
            GivenName = givenName,
            FamilyName = familyName,
            FullName = $"{givenName} {familyName}",
            DateOfBirth = dob,
            IsMinor = isMinor,
            CreatedAt = DateTime.UtcNow.AddMonths(-12),
        };
        await context.PersonProfiles.AddAsync(person, ct);

        if (!string.IsNullOrEmpty(phone))
        {
            await context.ContactPoints.AddAsync(
                new ContactPoint
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ContactId = contactId,
                    Type = ContactPointType.Phone,
                    Value = phone,
                    IsPrimary = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-12),
                },
                ct
            );
        }

        if (!string.IsNullOrEmpty(email))
        {
            await context.ContactPoints.AddAsync(
                new ContactPoint
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ContactId = contactId,
                    Type = ContactPointType.Email,
                    Value = email,
                    IsPrimary = false,
                    CreatedAt = DateTime.UtcNow.AddMonths(-12),
                },
                ct
            );
        }

        foreach (var r in roles)
        {
            await context.ContactRoles.AddAsync(
                new ContactRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = r.TenantId,
                    ContactId = contactId,
                    RoleType = r.Role,
                    ValidFrom = DateTime.UtcNow.AddYears(-1),
                    CreatedAt = DateTime.UtcNow.AddYears(-1),
                },
                ct
            );
        }

        await context.SaveChangesAsync(ct);
    }

    private static async Task SeedContactOrganizationAsync(
        ContactsDbContext context,
        Guid contactId,
        Guid tenantId,
        string displayName,
        string legalName,
        string taxId,
        string email,
        string phone,
        (Guid TenantId, ContactRoleType Role)[] roles,
        CancellationToken ct
    )
    {
        var existing = await context
            .Contacts.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                p =>
                    p.Id == contactId
                    || (p.TenantId == tenantId && p.DisplayName == displayName && !p.IsDeleted),
                ct
            );
        if (existing != null)
            return;

        var orgContact = new Contact
        {
            Id = contactId,
            TenantId = tenantId,
            Type = ContactType.Organization,
            DisplayName = displayName,
            CreatedAt = DateTime.UtcNow.AddMonths(-15),
        };
        await context.Contacts.AddAsync(orgContact, ct);

        var org = new OrganizationProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = contactId,
            LegalName = legalName,
            TaxId = taxId,
            CreatedAt = DateTime.UtcNow.AddMonths(-15),
        };
        await context.OrganizationProfiles.AddAsync(org, ct);

        if (!string.IsNullOrEmpty(email))
        {
            await context.ContactPoints.AddAsync(
                new ContactPoint
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ContactId = contactId,
                    Type = ContactPointType.Email,
                    Value = email,
                    IsPrimary = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-15),
                },
                ct
            );
        }

        if (!string.IsNullOrEmpty(phone))
        {
            await context.ContactPoints.AddAsync(
                new ContactPoint
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ContactId = contactId,
                    Type = ContactPointType.Phone,
                    Value = phone,
                    IsPrimary = false,
                    CreatedAt = DateTime.UtcNow.AddMonths(-15),
                },
                ct
            );
        }

        foreach (var r in roles)
        {
            await context.ContactRoles.AddAsync(
                new ContactRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = r.TenantId,
                    ContactId = contactId,
                    RoleType = r.Role,
                    ValidFrom = DateTime.UtcNow.AddYears(-2),
                    CreatedAt = DateTime.UtcNow.AddYears(-2),
                },
                ct
            );
        }

        await context.SaveChangesAsync(ct);
    }

    private static async Task SeedMergeCandidatesAsync(
        ContactsDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingCandidateIds = (
            await context
                .MergeCandidates.IgnoreQueryFilters()
                .Select(m => m.DuplicateContactId)
                .ToListAsync(ct)
        ).ToHashSet();

        var existingContactIds = (
            await context.Contacts.IgnoreQueryFilters().Select(p => p.Id).ToListAsync(ct)
        ).ToHashSet();
        var duplicateConfigs = new[]
        {
            // Ahly Pair 1 (Omar Farouk duplicate)
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                PrimaryContactId = DevSeedConstants.AthleteOmarContactId,
                DuplicateContactId = DevSeedConstants.DuplicateOmarContactId,
                DisplayName = "Omar F. Abdel-Rahman / عمر ف. عبد الرحمن",
                GivenName = "Omar F.",
                FamilyName = "Abdel-Rahman",
                Dob = new DateTime(2008, 3, 10, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = true,
                Phone = "+201099887766",
                Email = "omar.abdelrahman@scripe-dev.local",
                Score = 0.88m,
                Reason = "Exact phone match (+201099887766) and high phonetic similarity between 'Omar Farouk' and 'Omar F. Abdel-Rahman'.",
            },
            // Ahly Pair 2 (Transliteration variant of Mohamed El-Shenawy)
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                PrimaryContactId = new Guid("5b6c7d8e-9f01-4122-8334-b2c3d4e5f6a7"),
                DuplicateContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.AhlyTenantId,
                    "dup-person",
                    2
                ),
                DisplayName = "Mohamed A. El Shenawy / محمد أحمد الشناوي",
                GivenName = "Mohamed A.",
                FamilyName = "El Shenawy",
                Dob = new DateTime(1988, 12, 18, 0, 0, 0, DateTimeKind.Utc),
                IsMinor = false,
                Phone = "+201001110001",
                Email = "m.shenawy2@alahlyegypt.example",
                Score = 0.92m,
                Reason = "Exact primary phone match (+201001110001) and slight hyphenation variance in family name 'El-Shenawy'.",
            },
            // City Pair 1 (Jack Sterling duplicate with middle initial)
            new
            {
                TenantId = DevSeedConstants.CityTenantId,
                PrimaryContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.CityTenantId,
                    "person",
                    1
                ),
                DuplicateContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.CityTenantId,
                    "dup-person",
                    1
                ),
                DisplayName = "Jack W. Sterling",
                GivenName = "Jack W.",
                FamilyName = "Sterling",
                Dob = DateTime.UtcNow.AddYears(-15).Date,
                IsMinor = true,
                Phone = "+447900017000",
                Email = "jack.sterling.alt@cityfootball.example",
                Score = 0.89m,
                Reason = "Phonetic similarity, matching birth year, and same residential district in Manchester.",
            },
            // City Pair 2 (Marcus Walker nickname variation)
            new
            {
                TenantId = DevSeedConstants.CityTenantId,
                PrimaryContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.CityTenantId,
                    "person",
                    4
                ),
                DuplicateContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.CityTenantId,
                    "dup-person",
                    2
                ),
                DisplayName = "Mark Walker",
                GivenName = "Mark",
                FamilyName = "Walker",
                Dob = DateTime.UtcNow.AddYears(-38).Date,
                IsMinor = false,
                Phone = "+447900048000",
                Email = "m.walker@cityfootball.example",
                Score = 0.85m,
                Reason = "Common nickname diminutive 'Mark' for 'Marcus Walker' and identical postal address.",
            },
            // Falcon Pair 1 (Rashid Al-Maktoum transliteration variant)
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                PrimaryContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.FalconTenantId,
                    "person",
                    1
                ),
                DuplicateContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.FalconTenantId,
                    "dup-person",
                    1
                ),
                DisplayName = "Rashed Al Maktoum / راشد آل مكتوم",
                GivenName = "Rashed",
                FamilyName = "Al Maktoum",
                Dob = DateTime.UtcNow.AddYears(-16).Date,
                IsMinor = true,
                Phone = "+971500001700",
                Email = "rashed.maktoum@falconsports.example",
                Score = 0.91m,
                Reason = "Arabic-to-Latin transliteration variance 'Rashed' vs 'Rashid' and matching parent contact info.",
            },
            // Falcon Pair 2 (Tariq Al-Ghaithi phonetic similarity)
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                PrimaryContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.FalconTenantId,
                    "person",
                    3
                ),
                DuplicateContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.FalconTenantId,
                    "dup-person",
                    2
                ),
                DisplayName = "Tareq Al-Ghaithi / طارق الغيثي",
                GivenName = "Tareq",
                FamilyName = "Al-Ghaithi",
                Dob = DateTime.UtcNow.AddYears(-14).Date,
                IsMinor = true,
                Phone = "+971500003100",
                Email = "tareq.ghaithi@falconsports.example",
                Score = 0.87m,
                Reason = "Transliteration variance 'Tareq' vs 'Tariq' and matching academy enrollment record.",
            },
            // Apex Pair 1 (Sarah Connor spelling variant)
            new
            {
                TenantId = DevSeedConstants.ApexTenantId,
                PrimaryContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ApexTenantId,
                    "person",
                    1
                ),
                DuplicateContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ApexTenantId,
                    "dup-person",
                    1
                ),
                DisplayName = "Sara Connor",
                GivenName = "Sara",
                FamilyName = "Connor",
                Dob = DateTime.UtcNow.AddYears(-15).Date,
                IsMinor = true,
                Phone = "+151250001700",
                Email = "sara.c@apexchampions.example",
                Score = 0.93m,
                Reason = "Name variant 'Sara' vs 'Sarah' Connor with identical primary emergency telephone number.",
            },
            // Apex Pair 2 (Michael Foster diminutive)
            new
            {
                TenantId = DevSeedConstants.ApexTenantId,
                PrimaryContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ApexTenantId,
                    "person",
                    2
                ),
                DuplicateContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ApexTenantId,
                    "dup-person",
                    2
                ),
                DisplayName = "Mike Foster",
                GivenName = "Mike",
                FamilyName = "Foster",
                Dob = DateTime.UtcNow.AddYears(-14).Date,
                IsMinor = true,
                Phone = "+151250002400",
                Email = "mike.foster@swimfast.example",
                Score = 0.88m,
                Reason = "Diminutive 'Mike' for 'Michael Foster' and identical Austin home swimming club affiliation.",
            },
            // Community Pair 1 (Youssef Nasser transliteration variant)
            new
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                PrimaryContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.CommunityTenantId,
                    "person",
                    1
                ),
                DuplicateContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.CommunityTenantId,
                    "dup-person",
                    1
                ),
                DisplayName = "Yousef Nasser / يوسف ناصر",
                GivenName = "Yousef",
                FamilyName = "Nasser",
                Dob = DateTime.UtcNow.AddYears(-15).Date,
                IsMinor = true,
                Phone = "+201200017000",
                Email = "yousef.nasser@alexsports.example",
                Score = 0.90m,
                Reason = "Transliteration spelling variance 'Yousef' vs 'Youssef' and matching Alexandria national ID prefix.",
            },
            // Community Pair 2 (Mostafa Gamal variant)
            new
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                PrimaryContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.CommunityTenantId,
                    "person",
                    4
                ),
                DuplicateContactId = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.CommunityTenantId,
                    "dup-person",
                    2
                ),
                DisplayName = "Mustafa Gamal / مصطفى جمال",
                GivenName = "Mustafa",
                FamilyName = "Gamal",
                Dob = DateTime.UtcNow.AddYears(-14).Date,
                IsMinor = true,
                Phone = "+201200048000",
                Email = "mustafa.gamal@alexsports.example",
                Score = 0.89m,
                Reason = "English spelling variance 'Mustafa' vs 'Mostafa' and matching parent contact info in Stanley district.",
            },
        };

        foreach (var dup in duplicateConfigs)
        {
            if (existingCandidateIds.Contains(dup.DuplicateContactId))
                continue;

            if (!existingContactIds.Contains(dup.PrimaryContactId))
            {
                logger.LogWarning(
                    "Skipping ContactMergeCandidate for PrimaryContactId {Id} because it does not exist in Contacts.",
                    dup.PrimaryContactId
                );
                continue;
            }

            var dupContact = new Contact
            {
                Id = dup.DuplicateContactId,
                TenantId = dup.TenantId,
                Type = ContactType.Person,
                DisplayName = dup.DisplayName,
                CreatedAt = DateTime.UtcNow.AddMonths(-4),
            };
            await context.Contacts.AddAsync(dupContact, ct);

            var dupPerson = new PersonProfile
            {
                Id = Guid.NewGuid(),
                TenantId = dup.TenantId,
                ContactId = dup.DuplicateContactId,
                GivenName = dup.GivenName,
                FamilyName = dup.FamilyName,
                FullName = $"{dup.GivenName} {dup.FamilyName}",
                DateOfBirth = dup.Dob,
                IsMinor = dup.IsMinor,
                CreatedAt = DateTime.UtcNow.AddMonths(-4),
            };
            await context.PersonProfiles.AddAsync(dupPerson, ct);

            await context.ContactPoints.AddAsync(
                new ContactPoint
                {
                    Id = Guid.NewGuid(),
                    TenantId = dup.TenantId,
                    ContactId = dup.DuplicateContactId,
                    Type = ContactPointType.Phone,
                    Value = dup.Phone,
                    IsPrimary = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-4),
                },
                ct
            );

            await context.ContactPoints.AddAsync(
                new ContactPoint
                {
                    Id = Guid.NewGuid(),
                    TenantId = dup.TenantId,
                    ContactId = dup.DuplicateContactId,
                    Type = ContactPointType.Email,
                    Value = dup.Email,
                    IsPrimary = false,
                    CreatedAt = DateTime.UtcNow.AddMonths(-4),
                },
                ct
            );

            var candidate = new ContactMergeCandidate
            {
                Id = Guid.NewGuid(),
                TenantId = dup.TenantId,
                PrimaryContactId = dup.PrimaryContactId,
                DuplicateContactId = dup.DuplicateContactId,
                Status = MergeCandidateStatus.Pending,
                MatchScore = dup.Score,
                Reason = dup.Reason,
                CreatedAt = DateTime.UtcNow.AddDays(-3),
            };
            await context.MergeCandidates.AddAsync(candidate, ct);
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation(
            "Seeded 10 realistic ContactMergeCandidate duplicate pairs across all 5 operational tenants ✅"
        );
    }

    private static async Task SeedExpandedTenantContactsAsync(
        ContactsDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantData = new[]
        {
            (
                TenantId: DevSeedConstants.AhlyTenantId,
                Code: "AHLY",
                Country: "EG",
                PhonePrefix: "+2010",
                EmailDomain: "ahly-sports.example",
                GivenNames: new[]
                {
                    "Ahmed",
                    "Mohamed",
                    "Mahmoud",
                    "Omar",
                    "Youssef",
                    "Karim",
                    "Tarek",
                    "Hossam",
                    "Mostafa",
                    "Aly",
                    "Amr",
                    "Hassan",
                    "Khaled",
                    "Hany",
                    "Sherif",
                    "Marwan",
                    "Ziad",
                    "Seif",
                    "Ibrahim",
                    "Rami",
                    "Nour",
                    "Layla",
                    "Mariam",
                    "Sarah",
                    "Salma",
                    "Hana",
                    "Farida",
                    "Yasmin",
                    "Dina",
                    "Reem",
                    "Malak",
                    "Nada",
                    "Hoda",
                    "Rana",
                    "Zeina",
                    "Aya",
                    "Menna",
                    "Noha",
                    "Rania",
                    "Yomna",
                },
                FamilyNames: new[]
                {
                    "El-Shenawy",
                    "Ashour",
                    "Soliman",
                    "Gaballah",
                    "El-Hadary",
                    "Fathy",
                    "Abdel-Rahman",
                    "Farouk",
                    "Nour",
                    "Yehia",
                    "Mansour",
                    "Shawky",
                    "Gohar",
                    "Metwally",
                    "Tawfik",
                    "Radwan",
                    "Kamel",
                    "El-Sayed",
                    "Badawy",
                    "Hegazy",
                    "Wahba",
                    "Hamdy",
                    "Khedr",
                    "Darwish",
                    "Abdel-Aziz",
                    "Fawzy",
                    "Barakat",
                    "Shaker",
                    "Sobhy",
                    "Galal",
                    "Ezzat",
                    "Emara",
                    "Ghaly",
                    "Zaher",
                    "Helmy",
                    "Kassem",
                    "Nabil",
                    "Mourad",
                    "Samy",
                    "Fayed",
                },
                OrgNames: new[]
                {
                    "Gezira Corporate Sports League",
                    "Cairo University Athletic Federation",
                    "Red Sea Padel Tour",
                    "Nile Petroleum Sports Syndicate",
                    "Misr Insurance Football Club",
                    "Smart Village Corporate Cup",
                    "Heliopolis Squash Association",
                    "Egyptian Junior Tennis Circuit",
                    "Sphinx Sports Equipment LLC",
                    "Pyramids Sports Medicine Clinic",
                    "New Cairo International Schools League",
                    "Alexandria Maritime Sports Union",
                    "Ahly Veterans Football Society",
                    "Delta Youth Athletic Foundation",
                    "Upper Egypt Sports Development",
                    "Cairo Padel Masters Invitational",
                    "Suez Canal Sports Authority",
                    "Al-Ahly Swimming Champions Club",
                    "Middle East Basketball Tour",
                    "North Coast Summer Games Committee",
                    "Zamalek Padel Invitational Club",
                    "Maadi Community Tennis League",
                    "Shooting Club Junior Swimming Union",
                    "6th of October Corporate Sports Consortium",
                    "Tagamoa Elite Football Academy",
                    "Borg El Arab Sports Complex",
                    "El Gezira Riding & Polo Association",
                    "Wadi Degla Squash Circuit",
                    "Smouha Padel Trophy Series",
                    "Mansoura Athletic Youth Society",
                    "Tanta Grassroots Football Federation",
                    "Port Said Maritime Sports League",
                    "Ismailia Canal Athletic Union",
                    "Assiut Youth Sports Center",
                    "Sohag Regional Football Association",
                    "Aswan Nile Rowing Federation",
                    "Luxor Heritage Marathon Committee",
                    "Giza Basketball Youth Foundation",
                    "Dokki Community Racquet League",
                    "Mohandessin Fitness Society",
                    "Zayed Sports District Alliance",
                    "New Operational Capital Sports Hub",
                    "Madinaty Athletic Union",
                    "Rehab Sports Federation",
                    "Shorouk City Junior League",
                    "Badr City Youth Center",
                    "Helwan University Sports Union",
                    "Ain Shams Athletics Committee",
                    "Cairo International Stadium League",
                    "Egypt National Veterans Association",
                }
            ),
            (
                TenantId: DevSeedConstants.CityTenantId,
                Code: "CITY",
                Country: "GB",
                PhonePrefix: "+4479",
                EmailDomain: "cityfootball.example",
                GivenNames: new[]
                {
                    "Jack",
                    "Kevin",
                    "Erling",
                    "Marcus",
                    "Oliver",
                    "Liam",
                    "Harry",
                    "George",
                    "Noah",
                    "Arthur",
                    "Leo",
                    "Oscar",
                    "Charlie",
                    "James",
                    "Thomas",
                    "Henry",
                    "William",
                    "Joshua",
                    "Ethan",
                    "Lucas",
                    "Emily",
                    "Olivia",
                    "Amelia",
                    "Isla",
                    "Ava",
                    "Mia",
                    "Ivy",
                    "Lily",
                    "Isabella",
                    "Rosie",
                    "Sophia",
                    "Grace",
                    "Freya",
                    "Willow",
                    "Florence",
                    "Ella",
                    "Charlotte",
                    "Phoebe",
                    "Evie",
                    "Sienna",
                },
                FamilyNames: new[]
                {
                    "Sterling",
                    "Vance",
                    "DeBruyne",
                    "Haaland",
                    "Walker",
                    "Smith",
                    "Jones",
                    "Taylor",
                    "Brown",
                    "Wilson",
                    "Johnson",
                    "Davies",
                    "Robinson",
                    "Wright",
                    "Thompson",
                    "Evans",
                    "White",
                    "Roberts",
                    "Green",
                    "Hall",
                    "Wood",
                    "Jackson",
                    "Clarke",
                    "Edwards",
                    "Turner",
                    "Phillips",
                    "Campbell",
                    "Parker",
                    "Collins",
                    "Stewart",
                    "Sanchez",
                    "Morris",
                    "Rogers",
                    "Reed",
                    "Cook",
                    "Morgan",
                    "Bell",
                    "Murphy",
                    "Bailey",
                    "Cooper",
                },
                OrgNames: new[]
                {
                    "Etihad Corporate Football Challenge",
                    "Greater Manchester Youth FA",
                    "Cheshire Junior League",
                    "North West Sports Medicine Institute",
                    "Manchester Old Boys Invitational",
                    "Salford Quays Athletic Association",
                    "Lancashire Padel Open",
                    "Trafford Schools Football Association",
                    "Peak District Running Club",
                    "Pennine Racquet Club",
                    "Pennine Performance Physio",
                    "British Universities Sports Association",
                    "Stretford Youth Foundation",
                    "City Football Alumni Network",
                    "Merseyside Corporate League",
                    "Yorkshire Junior Cup",
                    "Cumbria Grassroots Soccer",
                    "Premier Performance Equipment Ltd",
                    "North West Athletics Council",
                    "Manchester Indoor Dome Society",
                    "Stockport County Youth League",
                    "Oldham Athletic Grassroots FA",
                    "Rochdale Community Football Trust",
                    "Bury Junior Sports Federation",
                    "Bolton Wanderers Youth Academy Alliance",
                    "Wigan Athletic Community Trust",
                    "Blackburn Rovers Grassroots League",
                    "Preston North End Schools FA",
                    "Burnley Community Sports Network",
                    "Macclesfield Racquet & Padel Club",
                    "Altrincham FC Youth Development",
                    "Sale Sharks Rugby & Athletic Foundation",
                    "Didsbury Community Sports Pavilion",
                    "Chorlton Athletic Society",
                    "Wilmslow Tennis & Racquet Union",
                    "Knutsford Equestrian & Sports League",
                    "Alderley Edge Sports Association",
                    "Warrington Youth Athletic League",
                    "Halton Sports Development Trust",
                    "Liverpool City Corporate Challenge",
                    "Wirral Community Sports Alliance",
                    "Chester Racquet & Tennis Club",
                    "Northwich Junior Football Cup",
                    "Crewe Alexandra Youth Foundation",
                    "Stoke-on-Trent Grassroots FA",
                    "Derbyshire Peak Running Alliance",
                    "Sheffield Youth Sports Coalition",
                    "Leeds Corporate Sports Network",
                    "Yorkshire Athletic Foundation",
                    "Northern England Multisport Federation",
                }
            ),
            (
                TenantId: DevSeedConstants.FalconTenantId,
                Code: "FALCON",
                Country: "AE",
                PhonePrefix: "+97150",
                EmailDomain: "falconsports.example",
                GivenNames: new[]
                {
                    "Rashid",
                    "Zayed",
                    "Tariq",
                    "Saeed",
                    "Fatima",
                    "Mariam",
                    "Omar",
                    "Khalid",
                    "Mansoor",
                    "Hamdan",
                    "Sultan",
                    "Maktoum",
                    "Butti",
                    "Suhail",
                    "Salem",
                    "Humaid",
                    "Saif",
                    "Majid",
                    "Nasser",
                    "Abdullah",
                    "Fernando",
                    "Paula",
                    "Alejandro",
                    "Sofia",
                    "Carlos",
                    "Lucia",
                    "Juan",
                    "Elena",
                    "Mateo",
                    "Carmen",
                    "Diego",
                    "Maria",
                    "Lucas",
                    "Valentina",
                    "Pablo",
                    "Camila",
                    "Javier",
                    "Martina",
                    "Daniel",
                    "Isabella",
                },
                FamilyNames: new[]
                {
                    "Al-Maktoum",
                    "Mansoor",
                    "Al-Ghaithi",
                    "Al-Zahra",
                    "Al-Nuaimi",
                    "Al-Futtaim",
                    "Al-Qasimi",
                    "Al-Falasi",
                    "Al-Marri",
                    "Al-Suwaidi",
                    "Al-Ketbi",
                    "Al-Shamsi",
                    "Al-Dhaheri",
                    "Al-Mazrouei",
                    "Al-Romaithi",
                    "Belasteguín",
                    "Josemaría",
                    "Lebrón",
                    "Galán",
                    "Tapia",
                    "Coello",
                    "Di Nenno",
                    "Stupaczuk",
                    "Chingotto",
                    "Navarro",
                    "Sánchez",
                    "Triay",
                    "Brea",
                    "González",
                    "Ortega",
                    "Sharif",
                    "Taryam",
                    "Lootah",
                    "Gargash",
                    "Habtoor",
                    "Rostamani",
                    "Naboodah",
                    "Zarooni",
                    "Gurg",
                    "Buhaleeba",
                },
                OrgNames: new[]
                {
                    "Dubai Sports Council Padel Series",
                    "Emirates Padel Federation League",
                    "Gulf Racquet Championships",
                    "Jumeirah Beach Hotel Tournament",
                    "DIFC Corporate Padel Cup",
                    "Al Barsha Tennis Academy",
                    "Dubai Silicon Oasis Sports Club",
                    "Meydan Racquet Pavilion",
                    "Abu Dhabi Sports Council Open",
                    "Sharjah Padel Masters",
                    "Middle East Sports Nutrition FZ-LLC",
                    "Desert Falcon Gear & Apparel",
                    "Dubai Marina Tennis League",
                    "Palm Jumeirah Sports Association",
                    "Emaar Properties Sports Society",
                    "Al Ain Desert Racquet Club",
                    "Ras Al Khaimah Tennis Tour",
                    "Ajman Youth Padel League",
                    "Emirates Airlines Athletic Club",
                    "Arabian Gulf Racquet Network",
                    "Sharjah Equestrian & Racing Club",
                    "Ajman Coastal Sports Society",
                    "Umm Al Quwain Marine Sports Club",
                    "Ras Al Khaimah Adventure Sports Union",
                    "Fujairah Martial Arts Club",
                    "Al Dhafra Sports & Cultural Club",
                    "Baniyas Athletic Community",
                    "Al Jazira Youth Sports Academy",
                    "Al Wahda Sports Club League",
                    "Al Wasl Football & Sports Network",
                    "Al Nasr Club Community Division",
                    "Shabab Al Ahli Dubai Youth Union",
                    "Dubai Police Sports Association",
                    "Dubai Customs Athletic League",
                    "Roads & Transport Authority Sports Cup",
                    "Dubai Municipality Sports League",
                    "Abu Dhabi National Oil Sports Club",
                    "Mubadala Community Tennis Cup",
                    "Masdar City Sustainable Sports Society",
                    "Yas Marina Circuit Athletic Club",
                    "Saadiyat Island Beach Sports League",
                    "Dubai Festival City Sports Club",
                    "Downtown Dubai Fitness Coalition",
                    "Business Bay Corporate Cup",
                    "Dubai South Logistics Sports Union",
                    "Al Quoz Creative Sports Hub",
                    "Nad Al Sheba Sports Tournament",
                    "Meydan Horizon Athletic Society",
                    "Dubai Hills Estate Racquet League",
                    "Arabian Ranches Community Sports Club",
                }
            ),
            (
                TenantId: DevSeedConstants.ApexTenantId,
                Code: "APEX",
                Country: "US",
                PhonePrefix: "+15125",
                EmailDomain: "apexchampions.example",
                GivenNames: new[]
                {
                    "Sarah",
                    "Michael",
                    "Liam",
                    "Chloe",
                    "Bob",
                    "Katie",
                    "John",
                    "David",
                    "Matthew",
                    "Christopher",
                    "Andrew",
                    "Daniel",
                    "Brian",
                    "Anthony",
                    "Jason",
                    "Ryan",
                    "Nicholas",
                    "Tyler",
                    "Brandon",
                    "Austin",
                    "Jessica",
                    "Ashley",
                    "Amanda",
                    "Brittany",
                    "Megan",
                    "Samantha",
                    "Rachel",
                    "Lauren",
                    "Stephanie",
                    "Nicole",
                    "Elizabeth",
                    "Hannah",
                    "Taylor",
                    "Alexis",
                    "Victoria",
                    "Amber",
                    "Danielle",
                    "Courtney",
                    "Rebecca",
                    "Morgan",
                },
                FamilyNames: new[]
                {
                    "Connor",
                    "Phelps",
                    "Miller",
                    "Davis",
                    "Foster",
                    "Ledecky",
                    "Bowman",
                    "Smith",
                    "Johnson",
                    "Williams",
                    "Brown",
                    "Jones",
                    "Garcia",
                    "Rodriguez",
                    "Martinez",
                    "Hernandez",
                    "Lopez",
                    "Gonzalez",
                    "Wilson",
                    "Anderson",
                    "Thomas",
                    "Taylor",
                    "Moore",
                    "Jackson",
                    "Martin",
                    "Lee",
                    "Perez",
                    "Thompson",
                    "White",
                    "Harris",
                    "Sanchez",
                    "Clark",
                    "Ramirez",
                    "Lewis",
                    "Robinson",
                    "Walker",
                    "Young",
                    "Allen",
                    "King",
                    "Wright",
                },
                OrgNames: new[]
                {
                    "USA Swimming Lone Star Division",
                    "Texas Interscholastic Swim Coaches Association",
                    "Austin Triathlon Club",
                    "Hill Country Aquatics Foundation",
                    "Longhorn Masters Swimming",
                    "Barton Springs Open Water Series",
                    "Austin Youth Water Polo League",
                    "Texas State University Athletic Dept",
                    "Central Texas Physical Therapy Group",
                    "Lonestar Fitness League",
                    "ATX Crossfit Coalition",
                    "Round Rock Swim Academy",
                    "Lake Travis High School Athletics",
                    "Cedar Park Aquatics Alliance",
                    "Texas Junior Olympic Development",
                    "Buda Athletic Conditioning Center",
                    "San Marcos River Triathlon Association",
                    "Austin Corporate Wellness Challenge",
                    "Capital City Swim Club",
                    "Southwest Aquatics Equipment Suppliers",
                    "San Antonio Aquatics Federation",
                    "Houston Swim Club Alliance",
                    "Dallas-Fort Worth Metroplex Aquatics",
                    "Texas Gulf Coast Swimming Union",
                    "Alamo City Masters Swimming",
                    "Corpus Christi Bay Aquatics",
                    "El Paso Desert Swim League",
                    "Lubbock Raider Athletic Club",
                    "Amarillo Panhandle Sports Alliance",
                    "Waco Brazos River Triathlon Club",
                    "College Station Aggie Aquatics",
                    "Beaumont Golden Triangle Athletic Union",
                    "Tyler Rose City Sports Coalition",
                    "Abilene Big Country Swimming League",
                    "Wichita Falls Youth Athletic Trust",
                    "Midland-Odessa Energy Sports League",
                    "Rio Grande Valley Aquatics Union",
                    "McAllen Palm City Sports League",
                    "Brownsville Coastal Athletic Association",
                    "Laredo Gateway Youth Sports",
                    "New Braunfels Canyon Lake Aquatics",
                    "Boerne Hill Country Sports Association",
                    "Georgetown Sun City Athletic Club",
                    "Pflugerville Falcon Athletic League",
                    "Kyle-Buda Sports Development",
                    "Dripping Springs Youth Sports Foundation",
                    "Wimberley Valley Athletic League",
                    "Marble Falls Highland Lakes Sports",
                    "Fredericksburg Texas Hill Sports",
                    "Kerrville Guadalupe River Swim Club",
                }
            ),
            (
                TenantId: DevSeedConstants.CommunityTenantId,
                Code: "COMMUNITY",
                Country: "EG",
                PhonePrefix: "+2012",
                EmailDomain: "alexsports.example",
                GivenNames: new[]
                {
                    "Youssef",
                    "Mona",
                    "Essam",
                    "Mostafa",
                    "Kareem",
                    "Nour",
                    "Tamer",
                    "Hazem",
                    "Walid",
                    "Ziad",
                    "Belal",
                    "Hamza",
                    "Marwan",
                    "Anas",
                    "Yassin",
                    "Adam",
                    "Malek",
                    "Yehia",
                    "Bassel",
                    "Shady",
                    "Dina",
                    "Salma",
                    "Radwa",
                    "Mai",
                    "Aya",
                    "Yasmin",
                    "Menna",
                    "Nada",
                    "Rawan",
                    "Habiba",
                    "Shahd",
                    "Jana",
                    "Maryam",
                    "Kenzy",
                    "Laila",
                    "Farida",
                    "Hana",
                    "Nardin",
                    "Karma",
                    "Talia",
                },
                FamilyNames: new[]
                {
                    "Nasser",
                    "Ibrahim",
                    "El-Hadary",
                    "Gamal",
                    "Said",
                    "Hassan",
                    "Mansour",
                    "Osman",
                    "Shawky",
                    "Qasim",
                    "Badran",
                    "Helal",
                    "Zaher",
                    "Fawzy",
                    "Rady",
                    "Amer",
                    "Metwally",
                    "Shaban",
                    "Bakr",
                    "Refaat",
                    "Sabry",
                    "Helmy",
                    "Magdy",
                    "Wahid",
                    "Bayoumi",
                    "Shokry",
                    "Hafez",
                    "Sadek",
                    "Younis",
                    "Negm",
                    "Gaber",
                    "Anan",
                    "Ashry",
                    "Allam",
                    "Erian",
                    "Attia",
                    "Awad",
                    "Barakat",
                    "Beshir",
                    "Dewidar",
                },
                OrgNames: new[]
                {
                    "Alexandria Youth Centers Union",
                    "Stanley Coastal Sports Club",
                    "Smouha Grassroots League",
                    "Sporting Youth Charity Foundation",
                    "Bibliotheca Alexandrina Cultural Sports Society",
                    "Mediterranean Youth Athletic League",
                    "Abu Qir Maritime Sports Cup",
                    "Sidi Bishr Community Football Association",
                    "Montaza Summer Games League",
                    "Alexandria Schools Athletic Union",
                    "Glym Coast Racquet Club",
                    "Roushdy Youth Fitness Society",
                    "Cleopatra Beach Volleyball Cup",
                    "Ibrahimia Community Sports League",
                    "Mandara Junior Football Tournament",
                    "Alexandria Girls Sports Initiative",
                    "Karmouz Youth Development Club",
                    "Bahary Traditional Rowing Association",
                    "Alexandria Grassroots Coaching Academy",
                    "Eastern Harbor Athletic Union",
                    "Glim Bay Community Sailing Club",
                    "San Stefano Racquet Pavilion",
                    "Camp Caesar Community Youth Hub",
                    "Shatby Sports & Cultural Society",
                    "Azarita Community Athletic Association",
                    "Mansheya Commercial Sports Union",
                    "Gomrok Traditional Maritime Sports",
                    "Anfoushy Fishermen Athletic Society",
                    "Ras El Tin Coastal Sports Center",
                    "Wardian Community Sports Foundation",
                    "Dekheila Industrial Workers Club",
                    "Agami Summer Sports League",
                    "Hanoville Community Youth League",
                    "Bitash Beach Sports Association",
                    "King Mariout Country Sports Club",
                    "Amreya Agricultural Athletic Union",
                    "Nobareya Regional Sports Network",
                    "Kafr El Dawar Textile Sports League",
                    "Damanhour Beheira Athletic Union",
                    "Rosetta Nile Estuary Sports Club",
                    "Idku Coastal Youth Sports Trust",
                    "Borg El Arab Tech City Sports Hub",
                    "Mamoura Beach Football Cup",
                    "Abu Qir Engineering Sports Society",
                    "Miami Alexandria Coastal Cup",
                    "Asafra Youth Athletic League",
                    "Seyouf Community Sports Foundation",
                    "Victoria Alexandria Racquet League",
                    "Lorran Alexandria Youth Club",
                    "Bolkley Community Sports League",
                }
            ),
            (
                TenantId: DevSeedConstants.ArabContractorsTenantId,
                Code: "ACFC",
                Country: "EG",
                PhonePrefix: "+2011",
                EmailDomain: "arabcontractors.example",
                GivenNames: new[]
                {
                    "Ahmed",
                    "Omar",
                    "Karim",
                    "Tarek",
                    "Mohamed",
                    "Mahmoud",
                    "Mostafa",
                    "Youssef",
                    "Khaled",
                    "Hassan",
                    "Hossam",
                    "Amr",
                    "Sherif",
                    "Walid",
                    "Ibrahim",
                    "Alaa",
                    "Emad",
                    "Shawky",
                    "Reda",
                    "Osama",
                    "Nour",
                    "Mariam",
                    "Salma",
                    "Layla",
                    "Farida",
                    "Yasmin",
                    "Dina",
                    "Hana",
                    "Malak",
                    "Nada",
                    "Rana",
                    "Menna",
                    "Aya",
                    "Zeina",
                    "Habiba",
                    "Kenzy",
                    "Jana",
                    "Laila",
                    "Sarah",
                    "Reem",
                },
                FamilyNames: new[]
                {
                    "Hassan",
                    "Salah",
                    "Gamal",
                    "Mustafa",
                    "El-Ashry",
                    "El-Nahhas",
                    "Gharib",
                    "Nabil",
                    "Ouda",
                    "Sedky",
                    "Nabih",
                    "Mabrouk",
                    "Salem",
                    "Sabry",
                    "Elneny",
                    "Ali",
                    "El-Batal",
                    "Noureddine",
                    "El-Halawany",
                    "Najah",
                    "Tarek",
                    "El-Gohary",
                    "El-Halaby",
                    "El-Husseiny",
                    "Zaki",
                    "Soliman",
                    "Fathy",
                    "Mansour",
                    "Abdel-Aziz",
                    "El-Khashab",
                    "El-Masry",
                    "Radwan",
                    "Metwally",
                    "Ashour",
                    "Farouk",
                    "Ibrahim",
                    "Barakat",
                    "Gomaa",
                    "Kamel",
                    "Shalaby",
                },
                OrgNames: new[]
                {
                    "Arab Contractors Engineering Sports Federation",
                    "Osman Group Corporate Football League",
                    "Nasr City Engineering Athletic Club",
                    "El-Gabal El-Akhdar Youth Academy",
                    "5th Settlement Padel & Tennis Union",
                    "Cairo Contractors Construction Cup",
                    "Mokawloon Infrastructure Sports Trust",
                    "Heliopolis Corporate Athletics Society",
                    "Madinet Nasr Youth Football League",
                    "Tagamoa Premier Padel Association",
                    "Cairo East Industrial Sports Council",
                    "Nile Valley Football Development Network",
                    "Egypt Premier Academy Showcase",
                    "New Cairo Schools Athletic Federation",
                    "Rehab & Tagamoa Junior Football Cup",
                    "Arab Contractors Alumni Sports Society",
                    "Gabal El-Akhdar Swimming Association",
                    "Cairo Engineering Syndicate Sports Hub",
                    "East Cairo Corporate Wellness Alliance",
                    "Katameya Sports & Fitness Coalition",
                    "Mostakbal City Youth Athletics",
                    "Badr Industrial Zone Football League",
                    "10th of Ramadan Contractors Sports Club",
                    "Sadat City Engineering Sports Union",
                    "New Operational Capital Football Cup",
                    "Ain Sokhna Coastal Retreat Sports",
                    "Suez Canal Contractors Athletic Club",
                    "Ismailia Engineering Youth Academy",
                    "Port Said Maritime Contractors League",
                    "Damietta Port Engineering Sports",
                    "Mansoura Delta Contractors Club",
                    "Tanta Engineering Athletic Union",
                    "Zagazig University Sports Partners",
                    "Banha Nile Delta Youth Football",
                    "Fayoum Oasis Training Camp Partners",
                    "Beni Suef Contractors Youth Hub",
                    "Minya Upper Egypt Football Academy",
                    "Assiut Engineering Sports Federation",
                    "Sohag Youth Athletic Development",
                    "Qena Nile Contractors Sports Club",
                    "Luxor Winter Training Camp Union",
                    "Aswan High Dam Engineering Club",
                    "Hurghada Red Sea Padel Open",
                    "Sharm El-Sheikh Corporate Cup",
                    "El-Gouna Football Invitational",
                    "Alexandria Contractors Maritime Club",
                    "Borg El-Arab Industrial Football Cup",
                    "Marsa Matrouh Summer Academy",
                    "Cairo ProSport Equipment Suppliers",
                    "Nile Hydration & Sports Nutrition Co.",
                }
            ),
        };

        var allContacts = new List<Contact>();
        var allPeople = new List<PersonProfile>();
        var allOrgs = new List<OrganizationProfile>();
        var allContactPoints = new List<ContactPoint>();
        var allRoles = new List<ContactRole>();
        var allRelationships = new List<ContactRelationship>();

        var existingContactIds = (
            await context.Contacts.IgnoreQueryFilters().Select(p => p.Id).ToListAsync(ct)
        ).ToHashSet();

        foreach (var td in tenantData)
        {
            // Seed 300 individuals per tenant:
            // 1-80: Youth Athletes (IsMinor = true)
            // 81-160: Parents/Guardians (IsMinor = false)
            // 161-240: Adult Competitive Players (IsMinor = false)
            // 241-280: Senior VIP / Corporate Members (IsMinor = false)
            // 281-300: Coaches, Staff, Referees & Physios (IsMinor = false)

            for (int i = 1; i <= 300; i++)
            {
                var contactId = DevSeedConstants.CreateDeterministicGuid(td.TenantId, "person", i);
                if (existingContactIds.Contains(contactId))
                    continue;

                bool isMinor = i <= 80;
                int givenIdx = (i - 1) % td.GivenNames.Length;
                int familyIdx = (i * 3 + 7) % td.FamilyNames.Length;
                string given = td.GivenNames[givenIdx];
                string family = td.FamilyNames[familyIdx];
                string fullName = $"{given} {family}";
                string displayName =
                    td.Country == "EG" ? $"{fullName} / {given} {family}" : fullName;

                DateTime dob = isMinor
                    ? DateTime.UtcNow.AddYears(-8 - (i % 10)).Date
                    : DateTime.UtcNow.AddYears(-20 - (i % 38)).Date;

                string primaryPhone = $"{td.PhonePrefix}{i:D4}{i * 7 % 10000:D4}";
                string altPhone = $"{td.PhonePrefix}{(i + 5000):D4}{((i * 11 + 3333) % 10000):D4}";
                string primaryEmail = $"{given.ToLower()}.{family.ToLower()}_{i}@{td.EmailDomain}";
                string altEmail = $"{given.ToLower()}.personal_{i}@gmail.com";

                allContacts.Add(
                    new Contact
                    {
                        Id = contactId,
                        TenantId = td.TenantId,
                        Type = ContactType.Person,
                        DisplayName = displayName,
                        CreatedAt = DateTime.UtcNow.AddMonths(-11),
                    }
                );

                allPeople.Add(
                    new PersonProfile
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        ContactId = contactId,
                        GivenName = given,
                        FamilyName = family,
                        FullName = fullName,
                        DateOfBirth = dob,
                        IsMinor = isMinor,
                        CreatedAt = DateTime.UtcNow.AddMonths(-11),
                    }
                );

                // 4 verified contact points per person
                allContactPoints.Add(
                    new ContactPoint
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        ContactId = contactId,
                        Type = ContactPointType.Phone,
                        Value = primaryPhone,
                        IsPrimary = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-11),
                    }
                );

                allContactPoints.Add(
                    new ContactPoint
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        ContactId = contactId,
                        Type = ContactPointType.Phone,
                        Value = altPhone,
                        IsPrimary = false,
                        CreatedAt = DateTime.UtcNow.AddMonths(-11),
                    }
                );

                allContactPoints.Add(
                    new ContactPoint
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        ContactId = contactId,
                        Type = ContactPointType.Email,
                        Value = primaryEmail,
                        IsPrimary = false,
                        CreatedAt = DateTime.UtcNow.AddMonths(-11),
                    }
                );

                allContactPoints.Add(
                    new ContactPoint
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        ContactId = contactId,
                        Type = ContactPointType.Email,
                        Value = altEmail,
                        IsPrimary = false,
                        CreatedAt = DateTime.UtcNow.AddMonths(-11),
                    }
                );

                // Roles
                if (isMinor)
                {
                    allRoles.Add(
                        new ContactRole
                        {
                            Id = Guid.NewGuid(),
                            TenantId = td.TenantId,
                            ContactId = contactId,
                            RoleType = ContactRoleType.Customer,
                            ValidFrom = DateTime.UtcNow.AddYears(-1),
                            CreatedAt = DateTime.UtcNow.AddYears(-1),
                        }
                    );
                }
                else if (i <= 160) // Parent / Guardian
                {
                    allRoles.Add(
                        new ContactRole
                        {
                            Id = Guid.NewGuid(),
                            TenantId = td.TenantId,
                            ContactId = contactId,
                            RoleType = ContactRoleType.Booker,
                            ValidFrom = DateTime.UtcNow.AddYears(-1),
                            CreatedAt = DateTime.UtcNow.AddYears(-1),
                        }
                    );
                    allRoles.Add(
                        new ContactRole
                        {
                            Id = Guid.NewGuid(),
                            TenantId = td.TenantId,
                            ContactId = contactId,
                            RoleType = ContactRoleType.Payer,
                            ValidFrom = DateTime.UtcNow.AddYears(-1),
                            CreatedAt = DateTime.UtcNow.AddYears(-1),
                        }
                    );
                }
                else if (i <= 240) // Adult competitive member
                {
                    allRoles.Add(
                        new ContactRole
                        {
                            Id = Guid.NewGuid(),
                            TenantId = td.TenantId,
                            ContactId = contactId,
                            RoleType = ContactRoleType.Customer,
                            ValidFrom = DateTime.UtcNow.AddYears(-1),
                            CreatedAt = DateTime.UtcNow.AddYears(-1),
                        }
                    );
                    allRoles.Add(
                        new ContactRole
                        {
                            Id = Guid.NewGuid(),
                            TenantId = td.TenantId,
                            ContactId = contactId,
                            RoleType = ContactRoleType.Booker,
                            ValidFrom = DateTime.UtcNow.AddYears(-1),
                            CreatedAt = DateTime.UtcNow.AddYears(-1),
                        }
                    );
                    allRoles.Add(
                        new ContactRole
                        {
                            Id = Guid.NewGuid(),
                            TenantId = td.TenantId,
                            ContactId = contactId,
                            RoleType = ContactRoleType.Payer,
                            ValidFrom = DateTime.UtcNow.AddYears(-1),
                            CreatedAt = DateTime.UtcNow.AddYears(-1),
                        }
                    );
                }
                else if (i <= 280) // Senior VIP / Corporate
                {
                    allRoles.Add(
                        new ContactRole
                        {
                            Id = Guid.NewGuid(),
                            TenantId = td.TenantId,
                            ContactId = contactId,
                            RoleType = ContactRoleType.Customer,
                            ValidFrom = DateTime.UtcNow.AddYears(-1),
                            CreatedAt = DateTime.UtcNow.AddYears(-1),
                        }
                    );
                    allRoles.Add(
                        new ContactRole
                        {
                            Id = Guid.NewGuid(),
                            TenantId = td.TenantId,
                            ContactId = contactId,
                            RoleType = ContactRoleType.Booker,
                            ValidFrom = DateTime.UtcNow.AddYears(-1),
                            CreatedAt = DateTime.UtcNow.AddYears(-1),
                        }
                    );
                    allRoles.Add(
                        new ContactRole
                        {
                            Id = Guid.NewGuid(),
                            TenantId = td.TenantId,
                            ContactId = contactId,
                            RoleType = ContactRoleType.Payer,
                            ValidFrom = DateTime.UtcNow.AddYears(-1),
                            CreatedAt = DateTime.UtcNow.AddYears(-1),
                        }
                    );
                }
                else // Coaches, Staff, Referees & Physios
                {
                    allRoles.Add(
                        new ContactRole
                        {
                            Id = Guid.NewGuid(),
                            TenantId = td.TenantId,
                            ContactId = contactId,
                            RoleType = ContactRoleType.Partner,
                            ValidFrom = DateTime.UtcNow.AddYears(-1),
                            CreatedAt = DateTime.UtcNow.AddYears(-1),
                        }
                    );
                    allRoles.Add(
                        new ContactRole
                        {
                            Id = Guid.NewGuid(),
                            TenantId = td.TenantId,
                            ContactId = contactId,
                            RoleType = ContactRoleType.Customer,
                            ValidFrom = DateTime.UtcNow.AddYears(-1),
                            CreatedAt = DateTime.UtcNow.AddYears(-1),
                        }
                    );
                    allRoles.Add(
                        new ContactRole
                        {
                            Id = Guid.NewGuid(),
                            TenantId = td.TenantId,
                            ContactId = contactId,
                            RoleType = ContactRoleType.Booker,
                            ValidFrom = DateTime.UtcNow.AddYears(-1),
                            CreatedAt = DateTime.UtcNow.AddYears(-1),
                        }
                    );
                }
            }

            // Seed 80 Guardian Relationships per tenant (Parent index i+80 is guardian of Minor index i)
            for (int i = 1; i <= 80; i++)
            {
                var minorContactId = DevSeedConstants.CreateDeterministicGuid(
                    td.TenantId,
                    "person",
                    i
                );
                var guardianContactId = DevSeedConstants.CreateDeterministicGuid(
                    td.TenantId,
                    "person",
                    i + 80
                );

                allRelationships.Add(
                    new ContactRelationship
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        SourceContactId = guardianContactId,
                        TargetContactId = minorContactId,
                        RelationshipType = ContactRelationshipType.Guardian,
                        ValidFrom = DateTime.UtcNow.AddYears(-8),
                        CreatedAt = DateTime.UtcNow.AddMonths(-11),
                    }
                );
            }

            // Seed 40 EmergencyContact Relationships for parents (Parent index i -> Adult index i+80)
            for (int i = 81; i <= 120; i++)
            {
                var parentContactId = DevSeedConstants.CreateDeterministicGuid(
                    td.TenantId,
                    "person",
                    i
                );
                var emergencyContactId = DevSeedConstants.CreateDeterministicGuid(
                    td.TenantId,
                    "person",
                    i + 80
                );

                allRelationships.Add(
                    new ContactRelationship
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        SourceContactId = parentContactId,
                        TargetContactId = emergencyContactId,
                        RelationshipType = ContactRelationshipType.EmergencyContact,
                        ValidFrom = DateTime.UtcNow.AddYears(-5),
                        CreatedAt = DateTime.UtcNow.AddMonths(-11),
                    }
                );
            }

            // Seed 30 EmergencyContact Relationships between adult members
            for (int i = 161; i <= 190; i++)
            {
                var sourceId = DevSeedConstants.CreateDeterministicGuid(td.TenantId, "person", i);
                var targetId = DevSeedConstants.CreateDeterministicGuid(
                    td.TenantId,
                    "person",
                    i + 1
                );

                allRelationships.Add(
                    new ContactRelationship
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        SourceContactId = sourceId,
                        TargetContactId = targetId,
                        RelationshipType = ContactRelationshipType.EmergencyContact,
                        ValidFrom = DateTime.UtcNow.AddYears(-3),
                        CreatedAt = DateTime.UtcNow.AddMonths(-11),
                    }
                );
            }

            // Seed 50 Organizations per tenant
            for (int i = 1; i <= td.OrgNames.Length; i++)
            {
                var orgContactId = DevSeedConstants.CreateDeterministicGuid(td.TenantId, "org", i);
                if (existingContactIds.Contains(orgContactId))
                    continue;

                var orgName = td.OrgNames[i - 1];
                string taxId = $"{td.Country}-TAX-{100000 + i * 37}";
                string orgPhone = $"{td.PhonePrefix}9000{i:D4}";
                string hotlinePhone = $"{td.PhonePrefix}8000{i:D4}";
                string orgEmail = $"info@org-{i}.{td.EmailDomain}";
                string billingEmail = $"billing@org-{i}.{td.EmailDomain}";

                allContacts.Add(
                    new Contact
                    {
                        Id = orgContactId,
                        TenantId = td.TenantId,
                        Type = ContactType.Organization,
                        DisplayName = orgName,
                        CreatedAt = DateTime.UtcNow.AddMonths(-12),
                    }
                );

                allOrgs.Add(
                    new OrganizationProfile
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        ContactId = orgContactId,
                        LegalName = orgName,
                        TaxId = taxId,
                        CreatedAt = DateTime.UtcNow.AddMonths(-12),
                    }
                );

                // 4 verified contact points per org
                allContactPoints.Add(
                    new ContactPoint
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        ContactId = orgContactId,
                        Type = ContactPointType.Phone,
                        Value = orgPhone,
                        IsPrimary = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-12),
                    }
                );

                allContactPoints.Add(
                    new ContactPoint
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        ContactId = orgContactId,
                        Type = ContactPointType.Phone,
                        Value = hotlinePhone,
                        IsPrimary = false,
                        CreatedAt = DateTime.UtcNow.AddMonths(-12),
                    }
                );

                allContactPoints.Add(
                    new ContactPoint
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        ContactId = orgContactId,
                        Type = ContactPointType.Email,
                        Value = orgEmail,
                        IsPrimary = false,
                        CreatedAt = DateTime.UtcNow.AddMonths(-12),
                    }
                );

                allContactPoints.Add(
                    new ContactPoint
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        ContactId = orgContactId,
                        Type = ContactPointType.Email,
                        Value = billingEmail,
                        IsPrimary = false,
                        CreatedAt = DateTime.UtcNow.AddMonths(-12),
                    }
                );

                allRoles.Add(
                    new ContactRole
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        ContactId = orgContactId,
                        RoleType =
                            (i % 3 == 0) ? ContactRoleType.Partner
                            : (i % 3 == 1) ? ContactRoleType.Vendor
                            : ContactRoleType.AcademyOrganization,
                        ValidFrom = DateTime.UtcNow.AddYears(-2),
                        CreatedAt = DateTime.UtcNow.AddYears(-2),
                    }
                );

                allRoles.Add(
                    new ContactRole
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        ContactId = orgContactId,
                        RoleType = ContactRoleType.Booker,
                        ValidFrom = DateTime.UtcNow.AddYears(-2),
                        CreatedAt = DateTime.UtcNow.AddYears(-2),
                    }
                );

                allRoles.Add(
                    new ContactRole
                    {
                        Id = Guid.NewGuid(),
                        TenantId = td.TenantId,
                        ContactId = orgContactId,
                        RoleType = ContactRoleType.Payer,
                        ValidFrom = DateTime.UtcNow.AddYears(-2),
                        CreatedAt = DateTime.UtcNow.AddYears(-2),
                    }
                );
            }
        }

        if (allContacts.Count > 0)
        {
            await context.Contacts.AddRangeAsync(allContacts, ct);
            await context.PersonProfiles.AddRangeAsync(allPeople, ct);
            await context.OrganizationProfiles.AddRangeAsync(allOrgs, ct);
            await context.ContactPoints.AddRangeAsync(allContactPoints, ct);
            await context.ContactRoles.AddRangeAsync(allRoles, ct);
            await context.ContactRelationships.AddRangeAsync(allRelationships, ct);
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Seeded {Count} expanded multi-tenant contacts, 750 relationship links, and 7000+ contact points ✅",
                allContacts.Count
            );
        }
    }
}
