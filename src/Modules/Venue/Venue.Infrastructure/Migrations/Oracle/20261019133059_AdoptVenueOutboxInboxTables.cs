using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AdoptVenueOutboxInboxTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The preceding generated migration performs the Oracle Venue schema transition.
            // This forward migration adopts any legacy initializer-created queues in place.
            migrationBuilder.Sql("""
                BEGIN
                    EXECUTE IMMEDIATE 'CREATE TABLE "VENUE"."OUTBOX_MESSAGES" (
                        "ID" RAW(16) NOT NULL,
                        "TYPE" VARCHAR2(500) NOT NULL,
                        "CONTENT" CLOB NOT NULL,
                        "OCCURRED_ON" TIMESTAMP NOT NULL,
                        "PROCESSED_ON" TIMESTAMP NULL,
                        "RETRY_COUNT" NUMBER(10) DEFAULT 0 NOT NULL,
                        "ERROR" CLOB NULL,
                        CONSTRAINT "PK_VENUE_OUTBOX_MESSAGES" PRIMARY KEY ("ID"))';
                EXCEPTION WHEN OTHERS THEN
                    IF SQLCODE != -955 THEN RAISE; END IF;
                END;
                """);
            migrationBuilder.Sql("""
                BEGIN
                    EXECUTE IMMEDIATE 'CREATE INDEX "VENUE"."IX_VENUE_OutboxMessages_ProcessedOn"
                        ON "VENUE"."OUTBOX_MESSAGES" ("PROCESSED_ON")';
                EXCEPTION WHEN OTHERS THEN
                    IF SQLCODE != -955 AND SQLCODE != -1408 THEN RAISE; END IF;
                END;
                """);
            migrationBuilder.Sql("""
                BEGIN
                    EXECUTE IMMEDIATE 'CREATE TABLE "VENUE"."INBOX_MESSAGES" (
                        "EVENT_ID" RAW(16) NOT NULL,
                        "HANDLER_NAME" VARCHAR2(500) NOT NULL,
                        "PROCESSED_ON" TIMESTAMP NOT NULL,
                        CONSTRAINT "PK_VENUE_INBOX_MESSAGES" PRIMARY KEY ("EVENT_ID", "HANDLER_NAME"))';
                EXCEPTION WHEN OTHERS THEN
                    IF SQLCODE != -955 THEN RAISE; END IF;
                END;
                """);
            migrationBuilder.Sql("""
                BEGIN
                    EXECUTE IMMEDIATE 'CREATE INDEX "VENUE"."IX_VENUE_InboxMessages_ProcessedOn"
                        ON "VENUE"."INBOX_MESSAGES" ("PROCESSED_ON")';
                EXCEPTION WHEN OTHERS THEN
                    IF SQLCODE != -955 AND SQLCODE != -1408 THEN RAISE; END IF;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Never drop durable queue tables during rollback.
        }
    }
}
