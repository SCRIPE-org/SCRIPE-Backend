using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AdoptVenueOutboxInboxTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Earlier releases provisioned these module tables through a Core initializer.
            // Adopt them in place when present; create the schema only if it is still absent.
            migrationBuilder.Sql("CREATE SCHEMA IF NOT EXISTS \"venue\";");
            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS "venue"."outbox_messages" (
                    "id" UUID NOT NULL,
                    "type" VARCHAR(500) NOT NULL,
                    "content" TEXT NOT NULL,
                    "occurred_on" TIMESTAMP WITH TIME ZONE NOT NULL,
                    "processed_on" TIMESTAMP WITH TIME ZONE NULL,
                    "retry_count" INTEGER NOT NULL DEFAULT 0,
                    "error" TEXT NULL,
                    CONSTRAINT "PK_venue_OutboxMessages" PRIMARY KEY ("id")
                );
                CREATE INDEX IF NOT EXISTS "IX_venue_OutboxMessages_ProcessedOn"
                    ON "venue"."outbox_messages" ("processed_on");
                """);
            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS "venue"."inbox_messages" (
                    "event_id" UUID NOT NULL,
                    "handler_name" VARCHAR(500) NOT NULL,
                    "processed_on" TIMESTAMP WITH TIME ZONE NOT NULL,
                    CONSTRAINT "PK_venue_InboxMessages" PRIMARY KEY ("event_id", "handler_name")
                );
                CREATE INDEX IF NOT EXISTS "IX_venue_InboxMessages_ProcessedOn"
                    ON "venue"."inbox_messages" ("processed_on");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Existing queue rows are durable business messages; rollback never drops them.
        }
    }
}
