using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class CreateOrganizationCoreOutboxInboxTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE SCHEMA IF NOT EXISTS "organizationcore";

                CREATE TABLE IF NOT EXISTS "organizationcore"."inbox_messages" (
                    "event_id" uuid NOT NULL,
                    "handler_name" character varying(500) NOT NULL,
                    "processed_on" timestamp with time zone NOT NULL,
                    CONSTRAINT "PK_inbox_messages" PRIMARY KEY ("event_id", "handler_name")
                );

                CREATE TABLE IF NOT EXISTS "organizationcore"."outbox_messages" (
                    "id" uuid NOT NULL,
                    "type" character varying(500) NOT NULL,
                    "content" text NOT NULL,
                    "occurred_on" timestamp with time zone NOT NULL,
                    "processed_on" timestamp with time zone NULL,
                    "retry_count" integer NOT NULL DEFAULT 0,
                    "error" text NULL,
                    CONSTRAINT "PK_outbox_messages" PRIMARY KEY ("id")
                );

                CREATE INDEX IF NOT EXISTS "IX_organizationcore_InboxMessages_ProcessedOn" ON "organizationcore"."inbox_messages" ("processed_on");

                CREATE INDEX IF NOT EXISTS "IX_organizationcore_OutboxMessages_ProcessedOn" ON "organizationcore"."outbox_messages" ("processed_on");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TABLE IF EXISTS "organizationcore"."inbox_messages";
                DROP TABLE IF EXISTS "organizationcore"."outbox_messages";
                """);
        }
    }
}
