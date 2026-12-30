using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds development customer accounts across organizations and access profiles.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedCustomerAccountsAsync(
        IdentityDbContext context,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingUsernames = (
            await context
                .CustomerAccounts.IgnoreQueryFilters()
                .Select(u => u.Username)
                .ToListAsync(ct)
        ).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var existingCustomerAccountIds = (
            await context.CustomerAccounts.IgnoreQueryFilters().Select(u => u.Id).ToListAsync(ct)
        ).ToHashSet();

        // 1. Well-known shared cross-tenant customer accounts
        var wellKnownCustomerAccounts = new[]
        {
            new
            {
                Id = DevSeedConstants.AthleteOmarContactId,
                Username = "omar.athlete",
                Email = "omar.farouk@ahly-dev.local",
                FirstName = "Omar",
                LastName = "Farouk",
                MiddleName = (string?)"Hassan",
                BirthDate = (DateTime?)DateTime.UtcNow.AddYears(-17),
                PhoneNumber = "+201000000003",
                TenantId = DevSeedConstants.AhlyTenantId,
            },
            new
            {
                Id = DevSeedConstants.ParentFaroukContactId,
                Username = "farouk.parent",
                Email = "farouk.parent@dev.local",
                FirstName = "Farouk",
                LastName = "Abdel-Rahman",
                MiddleName = (string?)null,
                BirthDate = (DateTime?)DateTime.UtcNow.AddYears(-48),
                PhoneNumber = "+201000000005",
                TenantId = DevSeedConstants.AhlyTenantId,
            },
            new
            {
                Id = DevSeedConstants.PhysioSarahContactId,
                Username = "sarah.physio",
                Email = "sarah.physio@falcon-dev.local",
                FirstName = "Sarah",
                LastName = "Mansour",
                MiddleName = (string?)"Ahmed",
                BirthDate = (DateTime?)DateTime.UtcNow.AddYears(-34),
                PhoneNumber = "+971501112233",
                TenantId = DevSeedConstants.FalconTenantId,
            },
            new
            {
                Id = DevSeedConstants.CoachTarekContactId,
                Username = "tarek.coach",
                Email = "tarek.coach@ahly-dev.local",
                FirstName = "Tarek",
                LastName = "Nour",
                MiddleName = (string?)null,
                BirthDate = (DateTime?)DateTime.UtcNow.AddYears(-42),
                PhoneNumber = "+201000000001",
                TenantId = DevSeedConstants.AhlyTenantId,
            },
            new
            {
                Id = DevSeedConstants.CoachKarimContactId,
                Username = "karim.coach",
                Email = "karim.coach@falcon-dev.local",
                FirstName = "Karim",
                LastName = "Zaki",
                MiddleName = (string?)null,
                BirthDate = (DateTime?)DateTime.UtcNow.AddYears(-29),
                PhoneNumber = "+971502223344",
                TenantId = DevSeedConstants.FalconTenantId,
            },
            new
            {
                Id = DevSeedConstants.AcfcCoachAhmedHassanContactId,
                Username = "ahmed.hassan.acfc",
                Email = "ahmed.hassan@acfc-dev.local",
                FirstName = "Ahmed",
                LastName = "Hassan",
                MiddleName = (string?)null,
                BirthDate = (DateTime?)DateTime.UtcNow.AddYears(-44),
                PhoneNumber = "+201100000001",
                TenantId = DevSeedConstants.ArabContractorsTenantId,
            },
            new
            {
                Id = DevSeedConstants.AcfcCoachOmarContactId,
                Username = "omar.coach.acfc",
                Email = "omar.coach@acfc-dev.local",
                FirstName = "Omar",
                LastName = "Gamal",
                MiddleName = (string?)null,
                BirthDate = (DateTime?)DateTime.UtcNow.AddYears(-36),
                PhoneNumber = "+201100000002",
                TenantId = DevSeedConstants.ArabContractorsTenantId,
            },
        };

        foreach (var u in wellKnownCustomerAccounts)
        {
            if (
                !existingCustomerAccountIds.Contains(u.Id)
                && !existingUsernames.Contains(u.Username)
            )
            {
                await context.CustomerAccounts.AddAsync(
                    new CustomerAccount
                    {
                        Id = u.Id,
                        Username = u.Username,
                        Email = u.Email,
                        FirstName = u.FirstName,
                        LastName = u.LastName,
                        MiddleName = u.MiddleName,
                        BirthDate = u.BirthDate,
                        PhoneNumber = u.PhoneNumber,
                        PasswordHash = hashedPassword,
                        TenantId = u.TenantId,
                        IsEmailVerified = true,
                        IsPhoneVerified = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-10),
                    },
                    ct
                );
                existingCustomerAccountIds.Add(u.Id);
                existingUsernames.Add(u.Username);
            }
        }
        await context.SaveChangesAsync(ct);

        // 2. Seed 300 portal customer accounts per tenant aligned 1:1 with Contacts records
        var tenantData = new[]
        {
            (DevSeedConstants.AhlyTenantId, "AHLY", "+2010", "ahly-sports.example"),
            (DevSeedConstants.CityTenantId, "CITY", "+4479", "cityfootball.example"),
            (DevSeedConstants.FalconTenantId, "FALCON", "+97150", "falconsports.example"),
            (DevSeedConstants.ApexTenantId, "APEX", "+1512", "apexchampions.example"),
            (DevSeedConstants.CommunityTenantId, "COMMUNITY", "+2012", "alexsports.example"),
            (DevSeedConstants.ArabContractorsTenantId, "ACFC", "+2011", "arabcontractors.example"),
        };

        var newCustomerAccounts = new List<CustomerAccount>();
        foreach (var (tenantId, code, phonePrefix, emailDomain) in tenantData)
        {
            for (int i = 1; i <= 300; i++)
            {
                var customerAccountId = DevSeedConstants.CreateDeterministicGuid(
                    tenantId,
                    "person",
                    i
                );
                if (existingCustomerAccountIds.Contains(customerAccountId))
                    continue;

                var username = $"{code.ToLower()}_user_{i:D3}";
                if (existingUsernames.Contains(username))
                    continue;

                string email = $"{code.ToLower()}.user{i:D3}@{emailDomain}";
                string phone = $"{phonePrefix}{i:D4}{i * 7 % 10000:D4}";

                bool isMinor = i <= 80;
                DateTime dob = isMinor
                    ? DateTime.UtcNow.AddYears(-8 - (i % 9)).Date
                    : DateTime.UtcNow.AddYears(-20 - (i % 35)).Date;

                newCustomerAccounts.Add(
                    new CustomerAccount
                    {
                        Id = customerAccountId,
                        Username = username,
                        Email = email,
                        FirstName = $"Athlete{i}",
                        LastName = $"{code}Member",
                        BirthDate = dob,
                        PhoneNumber = phone,
                        PasswordHash = hashedPassword,
                        TenantId = tenantId,
                        IsEmailVerified = true,
                        IsPhoneVerified = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-11),
                    }
                );

                existingCustomerAccountIds.Add(customerAccountId);
                existingUsernames.Add(username);
            }
        }

        if (newCustomerAccounts.Count > 0)
        {
            await context.CustomerAccounts.AddRangeAsync(newCustomerAccounts, ct);
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Seeded {Count} expanded multi-tenant customer accounts aligned with Contacts ✅",
                newCustomerAccounts.Count
            );
        }
    }
}
