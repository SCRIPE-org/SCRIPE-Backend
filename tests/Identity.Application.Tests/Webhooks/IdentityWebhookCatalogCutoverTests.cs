using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.DTOs;
using Identity.Application;
using Identity.Application.Commands.User;
using Xunit;

namespace Identity.Application.Tests.Webhooks;

public sealed class IdentityWebhookCatalogCutoverTests
{
    private sealed class RecordingRegistry : IWebhookEventRegistry
    {
        public List<WebhookEventTypeItem> Entries { get; } = [];

        public void Register(string key, string category, string descriptionEn) =>
            Entries.Add(new WebhookEventTypeItem(key, category, descriptionEn));

        public IReadOnlyList<WebhookEventTypeItem> GetAll() => Entries;
    }

    [Fact]
    public void Catalog_RegistersSixCanonicalUserEvents_AndZeroLegacyAdminEvents()
    {
        var registry = new RecordingRegistry();
        new IdentityWebhookEventCatalog().Register(registry);

        var expected = new[]
        {
            "user.created",
            "user.updated",
            "user.deleted",
            "user.blocked",
            "user.unblocked",
            "user.invited",
        };

        registry.Entries.Select(e => e.Key).Should().Contain(expected);
        registry
            .Entries.Where(e => expected.Contains(e.Key))
            .Should()
            .OnlyContain(e => e.Category == "User");
        registry
            .Entries.Select(e => e.Key)
            .Should()
            .NotContain(k => k.StartsWith("admin.", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void UserLifecycleCommands_EmitCanonicalUserWebhookEventKeys()
    {
        var create = new CreateUserCommand(
            "u",
            "First",
            "Last",
            null,
            "u@test.local",
            null,
            [],
            []
        );
        var update = new UpdateUserCommand("id", "First", "Last", null, "u@test.local", null, null);
        var delete = new DeleteUserCommand("id");
        var block = new SetUserActiveCommand("id", false);
        var unblock = new SetUserActiveCommand("id", true);

        create.WebhookEventType.Should().Be("user.created");
        update.WebhookEventType.Should().Be("user.updated");
        delete.WebhookEventType.Should().Be("user.deleted");
        block.ResolveWebhookEventType().Should().Be("user.blocked");
        unblock.ResolveWebhookEventType().Should().Be("user.unblocked");
    }
}
