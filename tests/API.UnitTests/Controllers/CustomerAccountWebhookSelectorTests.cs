using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Infrastructure.Database;
using Integrations.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace API.UnitTests.Controllers;

public sealed class CustomerAccountWebhookSelectorTests
{
    [Fact]
    public async Task RepositoryMatchesExactCustomerKeyAndGlobalWildcardOnly()
    {
        var options = new DbContextOptionsBuilder<PostgreSqlIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new PostgreSqlIntegrationsDbContext(options, new DatabaseOptions());
        string[] selectors =
        [
            "customer_account.created",
            "*",
            "user.created",
            "admin.created",
            "user.*",
            "customer_account.*",
            "customer_account.updated",
        ];
        foreach (var selector in selectors)
        {
            db.WebhookSubscriptions.Add(
                new WebhookSubscription
                {
                    Id = Guid.NewGuid(),
                    IsActive = true,
                    Url = "https://example.test/webhook",
                    Events = [selector],
                }
            );
        }
        await db.SaveChangesAsync();
        var repository = new WebhookRepository(db, Substitute.For<ITenantHierarchyService>());

        var matches = await repository.GetActiveByEventAsync("customer_account.created", default);

        Assert.Equal(2, matches.Count);
        Assert.Contains(matches, sub => sub.Events.Single() == "*");
        Assert.Contains(matches, sub => sub.Events.Single() == "customer_account.created");
    }
}
