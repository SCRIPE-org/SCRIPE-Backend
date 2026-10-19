using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AdoptVenueOutboxInboxTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Earlier releases could provision these tables through a Core initializer.
            // Guard adoption so applied queue data and schemas are not replaced.
            migrationBuilder.Sql("IF SCHEMA_ID(N'venue') IS NULL EXEC(N'CREATE SCHEMA [venue]');");
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[venue].[OutboxMessages]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [venue].[OutboxMessages] (
                        [Id] UNIQUEIDENTIFIER NOT NULL,
                        [Type] NVARCHAR(500) NOT NULL,
                        [Content] NVARCHAR(MAX) NOT NULL,
                        [OccurredOn] DATETIME2 NOT NULL,
                        [ProcessedOn] DATETIME2 NULL,
                        [RetryCount] INT NOT NULL DEFAULT 0,
                        [Error] NVARCHAR(MAX) NULL,
                        CONSTRAINT [PK_venue_OutboxMessages] PRIMARY KEY ([Id])
                    );
                END;
                IF NOT EXISTS (
                    SELECT 1 FROM sys.indexes
                    WHERE name = N'IX_venue_OutboxMessages_ProcessedOn'
                      AND object_id = OBJECT_ID(N'[venue].[OutboxMessages]', N'U'))
                    CREATE INDEX [IX_venue_OutboxMessages_ProcessedOn]
                        ON [venue].[OutboxMessages] ([ProcessedOn]);
                """);
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[venue].[InboxMessages]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [venue].[InboxMessages] (
                        [EventId] UNIQUEIDENTIFIER NOT NULL,
                        [HandlerName] NVARCHAR(500) NOT NULL,
                        [ProcessedOn] DATETIME2 NOT NULL,
                        CONSTRAINT [PK_venue_InboxMessages] PRIMARY KEY ([EventId], [HandlerName])
                    );
                END;
                IF NOT EXISTS (
                    SELECT 1 FROM sys.indexes
                    WHERE name = N'IX_venue_InboxMessages_ProcessedOn'
                      AND object_id = OBJECT_ID(N'[venue].[InboxMessages]', N'U'))
                    CREATE INDEX [IX_venue_InboxMessages_ProcessedOn]
                        ON [venue].[InboxMessages] ([ProcessedOn]);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Existing queue rows are durable business messages; rollback never drops them.
        }
    }
}
