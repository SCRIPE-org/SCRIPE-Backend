using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Contacts.Infrastructure.Services;
using Xunit;

namespace Contacts.Application.Tests;

public sealed class CrmPartyFuzzySearchTests
{
    private static SqlServerContactsDbContext CreateContext(
        Guid tenantId,
        ICurrentUser currentUser
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerContactsDbContext>()
            .UseInMemoryDatabase($"PartyFuzzy_{Guid.NewGuid():N}")
            .Options;
        return new SqlServerContactsDbContext(options, new DatabaseOptions(), currentUser);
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

        db.Contacts.AddRange(
            new Contact
            {
                Id = alNassrId,
                TenantId = tenantId,
                Type = ContactType.Organization,
                DisplayName = "Al-Nassr Commercial",
                IsActive = true,
            },
            new Contact
            {
                Id = ahmedId,
                TenantId = tenantId,
                Type = ContactType.Person,
                DisplayName = "Ahmed Al-Mansour",
                IsActive = true,
            },
            new Contact
            {
                Id = saraId,
                TenantId = tenantId,
                Type = ContactType.Person,
                DisplayName = "Sara Mansour",
                IsActive = true,
            }
        );

        db.ContactPoints.Add(
            new ContactPoint
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ContactId = saraId,
                Type = ContactPointType.Email,
                Value = "sara@alnassr.example",
                IsPrimary = true,
            }
        );

        await db.SaveChangesAsync();

        var service = new CrmContactDirectoryReadService(db, currentUser);

        // Hyphen-insensitive match
        var hyphenFree = await service.SearchContactIdsAsync("Al Nasr", "Organization");
        Assert.Contains(alNassrId, hyphenFree);

        // Reversed token order
        var reversed = await service.SearchContactIdsAsync("Commercial Nassr", "Organization");
        Assert.Contains(alNassrId, reversed);

        // Single-char typo on person name
        var typoAhmed = await service.SearchContactIdsAsync("Ahmd", "Person");
        Assert.Contains(ahmedId, typoAhmed);

        var typoSara = await service.SearchContactIdsAsync("Sarh", "Person");
        Assert.Contains(saraId, typoSara);

        // Email lookup scoped to Person
        var byEmail = await service.SearchContactIdsAsync("sara@alnassr.example", "Person");
        Assert.Contains(saraId, byEmail);
    }
}
