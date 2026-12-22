using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

public sealed class NotificationRecipientOwnershipTests
{
    [Theory]
    [InlineData(true, false, "operator@example.test", "operator@example.test")]
    [InlineData(false, true, "", "customer@example.test")]
    [InlineData(true, true, "", null)]
    [InlineData(true, true, "operator@example.test", null)]
    [InlineData(false, false, "", null)]
    public async Task UntypedRecipientRequiresOneUnambiguousAddress(
        bool hasAdmin,
        bool hasCustomer,
        string adminEmail,
        string? expected
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new PostgreSqlIdentityDbContext(
            options,
            new DatabaseOptions(),
            Substitute.For<ICurrentUser>()
        );
        var id = Guid.NewGuid();
        if (hasAdmin)
        {
            db.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = id,
                    TenantId = Guid.NewGuid(),
                    Username = "operator",
                    Email = adminEmail,
                    PasswordHash = "unused",
                }
            );
        }
        if (hasCustomer)
        {
            db.CustomerAccounts.Add(
                new CustomerAccount
                {
                    Id = id,
                    TenantId = Guid.NewGuid(),
                    Username = "customer",
                    Email = "customer@example.test",
                    PasswordHash = "unused",
                }
            );
        }
        await db.SaveChangesAsync();

        var address = await db.GetRecipientEmailAsync(id);

        address.Should().Be(expected);
    }
}
