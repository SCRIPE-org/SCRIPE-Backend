using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for PartyKernel module.
/// Seeds multicultural individuals, organizations, contact points, relationships,
/// and cross-tenant shared contacts (e.g., coaches and vendors active in multiple clubs).
/// </summary>
public class PartyKernelDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "PartyKernel";
    public int Order => 40;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("PartyKernelDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PartyKernelDbContext>();

        // ── 1. Shared Coach: Captain Tarek El-Sayed (Ahly + City FC) ─────────
        await SeedPartyPersonAsync(
            context,
            DevSeedConstants.CoachTarekPartyId,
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
                (DevSeedConstants.AhlyTenantId, PartyRoleType.Customer),
                (DevSeedConstants.CityTenantId, PartyRoleType.Partner)
            ],
            ct
        );

        // ── 2. Shared Physio: Dr. Sarah Jenkins (Falcon + Apex) ───────────────
        await SeedPartyPersonAsync(
            context,
            DevSeedConstants.PhysioSarahPartyId,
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
                (DevSeedConstants.FalconTenantId, PartyRoleType.Partner),
                (DevSeedConstants.ApexTenantId, PartyRoleType.Partner)
            ],
            ct
        );

        // ── 3. Parent: Farouk Abdel-Rahman (Ahly + Falcon) ────────────────────
        await SeedPartyPersonAsync(
            context,
            DevSeedConstants.ParentFaroukPartyId,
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
                (DevSeedConstants.AhlyTenantId, PartyRoleType.Booker),
                (DevSeedConstants.AhlyTenantId, PartyRoleType.Payer),
                (DevSeedConstants.FalconTenantId, PartyRoleType.Booker)
            ],
            ct
        );

        // ── 4. Youth Athlete: Omar Farouk (Ahly + Falcon) ─────────────────────
        await SeedPartyPersonAsync(
            context,
            DevSeedConstants.AthleteOmarPartyId,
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
                (DevSeedConstants.AhlyTenantId, PartyRoleType.Customer),
                (DevSeedConstants.FalconTenantId, PartyRoleType.Customer)
            ],
            ct
        );

        // ── 5. Parent-Child Relationship (Guardian) ──────────────────────────
        if (!await context.PartyRelationships.IgnoreQueryFilters().AnyAsync(r =>
            r.SourcePartyId == DevSeedConstants.ParentFaroukPartyId &&
            r.TargetPartyId == DevSeedConstants.AthleteOmarPartyId, ct))
        {
            await context.PartyRelationships.AddAsync(new PartyRelationship
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                SourcePartyId = DevSeedConstants.ParentFaroukPartyId,
                TargetPartyId = DevSeedConstants.AthleteOmarPartyId,
                RelationshipType = PartyRelationshipType.Guardian,
                ValidFrom = new DateTime(2008, 3, 10, 0, 0, 0, DateTimeKind.Utc),
                CreatedAt = DateTime.UtcNow.AddMonths(-12)
            }, ct);
            await context.SaveChangesAsync(ct);
            logger.LogInformation("Seeded Guardian Relationship: Farouk -> Omar");
        }

        // ── 6. Shared Vendor Organization (Ahly + City FC) ────────────────────
        var vendor = await context.Parties.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == DevSeedConstants.VendorProSportPartyId, ct);
        if (vendor == null)
        {
            vendor = new Party
            {
                Id = DevSeedConstants.VendorProSportPartyId,
                TenantId = DevSeedConstants.AhlyTenantId,
                Type = PartyType.Organization,
                DisplayName = "ProSport Equipment LLC / شركة بروسبورت الدولية للمعدات",
                CreatedAt = DateTime.UtcNow.AddMonths(-15)
            };
            await context.Parties.AddAsync(vendor, ct);

            await context.PartyOrganizations.AddAsync(new PartyOrganization
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                PartyId = vendor.Id,
                LegalName = "ProSport International Gear LLC",
                TaxId = "EGY-TAX-998811",
                CreatedAt = DateTime.UtcNow.AddMonths(-15)
            }, ct);

            await context.ContactPoints.AddAsync(new ContactPoint
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                PartyId = vendor.Id,
                Type = ContactPointType.Email,
                Value = "sales@prosport-gear.example",
                IsPrimary = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-15)
            }, ct);

            // Vendor roles across both Ahly and City FC!
            await context.PartyRoles.AddRangeAsync(
                new PartyRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.AhlyTenantId,
                    PartyId = vendor.Id,
                    RoleType = PartyRoleType.Vendor,
                    ValidFrom = DateTime.UtcNow.AddYears(-2),
                    CreatedAt = DateTime.UtcNow.AddYears(-2)
                },
                new PartyRole
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.CityTenantId,
                    PartyId = vendor.Id,
                    RoleType = PartyRoleType.Vendor,
                    ValidFrom = DateTime.UtcNow.AddYears(-1),
                    CreatedAt = DateTime.UtcNow.AddYears(-1)
                }
            );

            await context.SaveChangesAsync(ct);
            logger.LogInformation("Seeded Shared Vendor Organization: ProSport Equipment LLC (Ahly + City FC)");
        }

        // ── 7. Padel Pro Coach: Karim Mostafa (Falcon) ────────────────────────
        await SeedPartyPersonAsync(
            context,
            DevSeedConstants.CoachKarimPartyId,
            DevSeedConstants.FalconTenantId,
            "Coach Karim Mostafa / كريم مصطفى - مدرب البادل",
            "Karim",
            "Mostafa",
            new DateTime(1992, 8, 14, 0, 0, 0, DateTimeKind.Utc),
            isMinor: false,
            phone: "+971523344556",
            email: "karim.padel@scripe-dev.local",
            roles: [(DevSeedConstants.FalconTenantId, PartyRoleType.Customer)],
            ct
        );

        // ── 8. Merge Candidates ──────────────────────────────────────────────
        await SeedMergeCandidatesAsync(context, logger, ct);

        // ── 9. Initialize PartyTenantUsage ────────────────────────────────────
        foreach (var tenantId in DevSeedConstants.AllTenantIds)
        {
            var count = await context.Parties.IgnoreQueryFilters().CountAsync(p => p.TenantId == tenantId, ct);
            var usage = await context.PartyTenantUsages.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.TenantId == tenantId, ct);
            if (usage == null)
            {
                await context.PartyTenantUsages.AddAsync(PartyTenantUsage.Initialize(tenantId, count), ct);
            }
        }
        await context.SaveChangesAsync(ct);

        logger.LogInformation("PartyKernel dev test data seeding completed successfully ✅");
    }

    private static async Task SeedPartyPersonAsync(
        PartyKernelDbContext context,
        Guid partyId,
        Guid tenantId,
        string displayName,
        string givenName,
        string familyName,
        DateTime dob,
        bool isMinor,
        string phone,
        string email,
        (Guid TenantId, PartyRoleType Role)[] roles,
        CancellationToken ct
    )
    {
        var existing = await context.Parties.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == partyId, ct);
        if (existing != null) return;

        var party = new Party
        {
            Id = partyId,
            TenantId = tenantId,
            Type = PartyType.Person,
            DisplayName = displayName,
            CreatedAt = DateTime.UtcNow.AddMonths(-12)
        };
        await context.Parties.AddAsync(party, ct);

        var person = new PartyPerson
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = partyId,
            GivenName = givenName,
            FamilyName = familyName,
            FullName = $"{givenName} {familyName}",
            DateOfBirth = dob,
            IsMinor = isMinor,
            CreatedAt = DateTime.UtcNow.AddMonths(-12)
        };
        await context.PartyPeople.AddAsync(person, ct);

        if (!string.IsNullOrEmpty(phone))
        {
            await context.ContactPoints.AddAsync(new ContactPoint
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PartyId = partyId,
                Type = ContactPointType.Phone,
                Value = phone,
                IsPrimary = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-12)
            }, ct);
        }

        if (!string.IsNullOrEmpty(email))
        {
            await context.ContactPoints.AddAsync(new ContactPoint
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PartyId = partyId,
                Type = ContactPointType.Email,
                Value = email,
                IsPrimary = false,
                CreatedAt = DateTime.UtcNow.AddMonths(-12)
            }, ct);
        }

        foreach (var r in roles)
        {
            await context.PartyRoles.AddAsync(new PartyRole
            {
                Id = Guid.NewGuid(),
                TenantId = r.TenantId,
                PartyId = partyId,
                RoleType = r.Role,
                ValidFrom = DateTime.UtcNow.AddYears(-1),
                CreatedAt = DateTime.UtcNow.AddYears(-1)
            }, ct);
        }

        await context.SaveChangesAsync(ct);
    }

    private static async Task SeedMergeCandidatesAsync(
        PartyKernelDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var duplicateCandidateId = DevSeedConstants.DuplicateOmarPartyId;
        if (await context.Parties.IgnoreQueryFilters().AnyAsync(p => p.Id == duplicateCandidateId, ct))
        {
            return;
        }

        // Create duplicate party
        var dupParty = new Party
        {
            Id = duplicateCandidateId,
            TenantId = DevSeedConstants.AhlyTenantId,
            Type = PartyType.Person,
            DisplayName = "Omar F. Abdel-Rahman / عمر ف. عبد الرحمن",
            CreatedAt = DateTime.UtcNow.AddMonths(-3)
        };
        await context.Parties.AddAsync(dupParty, ct);

        var dupPerson = new PartyPerson
        {
            Id = Guid.NewGuid(),
            TenantId = DevSeedConstants.AhlyTenantId,
            PartyId = duplicateCandidateId,
            GivenName = "Omar F.",
            FamilyName = "Abdel-Rahman",
            FullName = "Omar F. Abdel-Rahman",
            DateOfBirth = new DateTime(2008, 3, 10, 0, 0, 0, DateTimeKind.Utc),
            IsMinor = true,
            CreatedAt = DateTime.UtcNow.AddMonths(-3)
        };
        await context.PartyPeople.AddAsync(dupPerson, ct);

        await context.ContactPoints.AddAsync(new ContactPoint
        {
            Id = Guid.NewGuid(),
            TenantId = DevSeedConstants.AhlyTenantId,
            PartyId = duplicateCandidateId,
            Type = ContactPointType.Phone,
            Value = "+201099887766",
            IsPrimary = true,
            CreatedAt = DateTime.UtcNow.AddMonths(-3)
        }, ct);

        var candidate = new MergeCandidate
        {
            Id = Guid.NewGuid(),
            TenantId = DevSeedConstants.AhlyTenantId,
            PrimaryPartyId = DevSeedConstants.AthleteOmarPartyId,
            DuplicatePartyId = duplicateCandidateId,
            Status = MergeCandidateStatus.Pending,
            MatchScore = 0.88m,
            Reason = "Exact phone match (+201099887766) and high phonetic similarity between 'Omar Farouk' and 'Omar F. Abdel-Rahman'.",
            CreatedAt = DateTime.UtcNow.AddDays(-2)
        };
        await context.MergeCandidates.AddAsync(candidate, ct);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded MergeCandidate duplicate pair: Omar Farouk vs Omar F. Abdel-Rahman (Score: 0.88)");
    }
}
