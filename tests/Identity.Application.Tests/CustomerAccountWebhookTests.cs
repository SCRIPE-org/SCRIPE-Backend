using Core.Application.Services;
using Identity.Application.Commands.CustomerAccount;

namespace Identity.Application.Tests;

public sealed class CustomerAccountWebhookTests
{
    [Fact]
    public void CatalogSeparatesCustomerAccountsFromOperationalAdmins()
    {
        var registry = new WebhookEventRegistry();
        new IdentityWebhookEventCatalog().Register(registry);
        var events = registry.GetAll().ToDictionary(item => item.Key);
        string[] actions = ["created", "updated", "deleted", "blocked", "unblocked", "invited"];

        foreach (var action in actions)
        {
            Assert.Equal("Customer Account", events[$"customer_account.{action}"].Category);
            Assert.Equal("Admin", events[$"admin.{action}"].Category);
            Assert.DoesNotContain($"user.{action}", events.Keys);
        }
    }

    [Fact]
    public void CustomerCommandsPublishTheRegisteredAccountEvents()
    {
        var register = new RegisterCustomerAccountCommand("customer", "unused", null, null, "club");
        var update = new UpdateCustomerAccountCommand(
            "account",
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null
        );
        var delete = new DeleteCustomerAccountCommand("account");
        var blocked = new SetCustomerAccountActiveCommand("account", false);
        var unblocked = new SetCustomerAccountActiveCommand("account", true);

        Assert.Equal("customer_account.created", register.WebhookEventType);
        Assert.Equal("customer_account.updated", update.WebhookEventType);
        Assert.Equal("customer_account.deleted", delete.WebhookEventType);
        Assert.Equal("customer_account.blocked", blocked.ResolveWebhookEventType());
        Assert.Equal("customer_account.unblocked", unblocked.ResolveWebhookEventType());
    }
}
