using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class CreateFinanceOutboxInboxTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE SCHEMA IF NOT EXISTS "finance";

                CREATE TABLE IF NOT EXISTS "finance"."inbox_messages" (
                    "event_id" uuid NOT NULL,
                    "handler_name" character varying(500) NOT NULL,
                    "processed_on" timestamp with time zone NOT NULL,
                    CONSTRAINT "PK_inbox_messages" PRIMARY KEY ("event_id", "handler_name")
                );

                CREATE TABLE IF NOT EXISTS "finance"."outbox_messages" (
                    "id" uuid NOT NULL,
                    "type" character varying(500) NOT NULL,
                    "content" text NOT NULL,
                    "occurred_on" timestamp with time zone NOT NULL,
                    "processed_on" timestamp with time zone NULL,
                    "retry_count" integer NOT NULL DEFAULT 0,
                    "error" text NULL,
                    CONSTRAINT "PK_outbox_messages" PRIMARY KEY ("id")
                );

                CREATE INDEX IF NOT EXISTS "IX_finance_InboxMessages_ProcessedOn" ON "finance"."inbox_messages" ("processed_on");

                CREATE INDEX IF NOT EXISTS "IX_finance_OutboxMessages_ProcessedOn" ON "finance"."outbox_messages" ("processed_on");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TABLE IF EXISTS "finance"."inbox_messages";
                DROP TABLE IF EXISTS "finance"."outbox_messages";
                """);
        }
    }
}
