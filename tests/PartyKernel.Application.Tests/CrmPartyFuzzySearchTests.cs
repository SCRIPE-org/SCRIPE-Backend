using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Services;
using Xunit;

namespace PartyKernel.Application.Tests;

public sealed class CrmPartyFuzzySearchTests
{
    private static SqlServerPartyKernelDbContext CreateContext(
        Guid tenantId,
        ICurrentUser currentUser
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerPartyKernelDbContext>()
            .UseInMemoryDatabase($"PartyFuzzy_{Guid.NewGuid():N}")
            .Options;
        return new SqlServerPartyKernelDbContext(options, new DatabaseOptions(), currentUser);
    }

    [Fact]
    public async Task SearchPartyIdsAsync_MatchesHyphenInsensitiveReversedMultiTokenAndTypoQueries()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.TenantId.Returns(tenantId);

        await using var db = CreateContext(tenantId, currentUser);

        var alNassrId = Guid.NewGuid();
        var ahmedId = Guid.NewGuid();
        var saraId = Guid.NewGuid();

        db.Parties.AddRange(
            new Party
            {
                Id = alNassrId,
                TenantId = tenantId,
                Type = PartyType.Organization,
                DisplayName = "Al-Nassr Commercial",
                IsActive = true,
            },
            new Party
            {
                Id = ahmedId,
                TenantId = tenantId,
                Type = PartyType.Person,
                DisplayName = "Ahmed Al-Mansour",
                IsActive = true,
            },
            new Party
            {
                Id = saraId,
                TenantId = tenantId,
                Type = PartyType.Person,
                DisplayName = "Sara Mansour",
                IsActive = true,
            }
        );

        db.ContactPoints.Add(
            new ContactPoint
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PartyId = saraId,
                Type = ContactPointType.Email,
                Value = "sara@alnassr.example",
                IsPrimary = true,
            }
        );

        await db.SaveChangesAsync();

        var service = new CrmPartyReadService(db, currentUser);

        // Hyphen-insensitive match
        var hyphenFree = await service.SearchPartyIdsAsync("Al Nasr", "Organization");
        Assert.Contains(alNassrId, hyphenFree);

        // Reversed token order
        var reversed = await service.SearchPartyIdsAsync("Commercial Nassr", "Organization");
        Assert.Contains(alNassrId, reversed);

        // Single-char typo on person name
        var typoAhmed = await service.SearchPartyIdsAsync("Ahmd", "Person");
        Assert.Contains(ahmedId, typoAhmed);

        var typoSara = await service.SearchPartyIdsAsync("Sarh", "Person");
        Assert.Contains(saraId, typoSara);

        // Email lookup scoped to Person
        var byEmail = await service.SearchPartyIdsAsync("sara@alnassr.example", "Person");
        Assert.Contains(saraId, byEmail);
    }
}
