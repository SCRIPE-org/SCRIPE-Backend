using Core.Domain.Entities;
using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Core.Application.Tests;

public sealed class BaseDbContextOutboxSchemaTests
{
    [Fact]
    public void BaseDbContext_maps_outbox_and_inbox_tables_to_module_schema()
    {
        var dbOptions = new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" };

        var builder = new DbContextOptionsBuilder<TestDefaultModuleDbContext>();
        builder.UseNpgsql("Host=localhost;Database=test;Username=postgres;Password=test");

        using var context = new TestDefaultModuleDbContext(builder.Options, dbOptions);
        var model = context.Model;

        // Verify default schema is set to module's schema
        Assert.Equal("testdefaultmodule", model.GetDefaultSchema());

        // Verify OutboxMessage mapping
        var outboxEntity = model.FindEntityType(typeof(OutboxMessage));
        Assert.NotNull(outboxEntity);
        Assert.Equal("outbox_messages", outboxEntity.GetTableName());
        Assert.Equal("testdefaultmodule", outboxEntity.GetSchema());

        // Verify InboxMessage mapping
        var inboxEntity = model.FindEntityType(typeof(InboxMessage));
        Assert.NotNull(inboxEntity);
        Assert.Equal("inbox_messages", inboxEntity.GetTableName());
        Assert.Equal("testdefaultmodule", inboxEntity.GetSchema());

        // Verify indexes are schema-scoped
        var outboxIndexes = outboxEntity.GetIndexes().ToList();
        Assert.Contains(
            outboxIndexes,
            idx => idx.GetDatabaseName() == "IX_testdefaultmodule_OutboxMessages_ProcessedOn"
        );

        var inboxIndexes = inboxEntity.GetIndexes().ToList();
        Assert.Contains(
            inboxIndexes,
            idx => idx.GetDatabaseName() == "IX_testdefaultmodule_InboxMessages_ProcessedOn"
        );
    }

    [Fact]
    public void BaseDbContext_respects_explicit_module_schema_override()
    {
        var dbOptions = new DatabaseOptions
        {
            Mode = "Single",
            Provider = "PostgreSql",
            Modules =
            {
                ["TestCustomModule"] = new ModuleDatabaseOptions
                {
                    Schema = "custom_orders_schema",
                },
            },
        };

        var builder = new DbContextOptionsBuilder<TestCustomModuleDbContext>();
        builder.UseNpgsql("Host=localhost;Database=test;Username=postgres;Password=test");

        using var context = new TestCustomModuleDbContext(builder.Options, dbOptions);
        var model = context.Model;

        Assert.Equal("custom_orders_schema", model.GetDefaultSchema());

        var outboxEntity = model.FindEntityType(typeof(OutboxMessage));
        Assert.NotNull(outboxEntity);
        Assert.Equal("custom_orders_schema", outboxEntity.GetSchema());
    }

    private sealed class TestDefaultModuleDbContext : BaseDbContext
    {
        public TestDefaultModuleDbContext(
            DbContextOptions<TestDefaultModuleDbContext> options,
            DatabaseOptions databaseOptions
        )
            : base(options, databaseOptions) { }

        protected override string? ModuleName => "TestDefaultModule";
    }

    private sealed class TestCustomModuleDbContext : BaseDbContext
    {
        public TestCustomModuleDbContext(
            DbContextOptions<TestCustomModuleDbContext> options,
            DatabaseOptions databaseOptions
        )
            : base(options, databaseOptions) { }

        protected override string? ModuleName => "TestCustomModule";
    }
}
