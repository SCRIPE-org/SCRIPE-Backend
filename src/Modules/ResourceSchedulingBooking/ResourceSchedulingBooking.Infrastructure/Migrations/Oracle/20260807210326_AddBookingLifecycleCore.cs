using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceSchedulingBooking.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddBookingLifecycleCore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BOOKING_IDEMPOTENCY_RECORDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OPERATION_NAME = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    IS_SUCCESS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    VALUE_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    VALUE_TYPE_NAME = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    ERROR_CODE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ERROR_MESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ERROR_TYPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BOOKING_IDEMPOTENCY_RECORDS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "RESERVATIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESERVATION_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REQUESTED_START_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REQUESTED_END_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    QUANTITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CUSTOMER_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BOOKER_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYER_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRICE_SNAPSHOT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RESERVATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_RESERVATIONS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                        column: x => x.RESOURCE_ID,
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RESOURCE_CAPACITY_BUCKETS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BUCKET_START_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CONSUMED_QUANTITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    UPDATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RESOURCE_CAPACITY_BUCKETS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_RESOURCE_CAPACITY_BUCKETS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                        column: x => x.RESOURCE_ID,
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BOOKING_REQUESTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESERVATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BOOKING_REQUESTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_BOOKING_REQUESTS_RESERVATIONS_RESERVATION_ID",
                        column: x => x.RESERVATION_ID,
                        principalTable: "RESERVATIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BOOKING_STATUS_HISTORIES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESERVATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FROM_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    TO_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRANSITION_CODE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    REASON = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CORRELATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BOOKING_STATUS_HISTORIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_BOOKING_STATUS_HISTORIES_RESERVATIONS_RESERVATION_ID",
                        column: x => x.RESERVATION_ID,
                        principalTable: "RESERVATIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BOOKING_HOLDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESERVATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BOOKING_REQUEST_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IDEMPOTENCY_KEY = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BOOKING_HOLDS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_BOOKING_HOLDS_BOOKING_REQUESTS_BOOKING_REQUEST_ID",
                        column: x => x.BOOKING_REQUEST_ID,
                        principalTable: "BOOKING_REQUESTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BOOKING_HOLDS_RESERVATIONS_RESERVATION_ID",
                        column: x => x.RESERVATION_ID,
                        principalTable: "RESERVATIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CAPACITY_LEDGER_ENTRIES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESERVATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BOOKING_HOLD_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    BUCKET_START_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    DELTA_QUANTITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REASON = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CAPACITY_LEDGER_ENTRIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CAPACITY_LEDGER_ENTRIES_BOOKING_HOLDS_BOOKING_HOLD_ID",
                        column: x => x.BOOKING_HOLD_ID,
                        principalTable: "BOOKING_HOLDS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CAPACITY_LEDGER_ENTRIES_RESERVATIONS_RESERVATION_ID",
                        column: x => x.RESERVATION_ID,
                        principalTable: "RESERVATIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CAPACITY_LEDGER_ENTRIES_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                        column: x => x.RESOURCE_ID,
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_HOLDS_BOOKING_REQUEST_ID",
                table: "BOOKING_HOLDS",
                column: "BOOKING_REQUEST_ID");

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_HOLDS_EXPIRES_AT_UTC_STATUS",
                table: "BOOKING_HOLDS",
                columns: new[] { "EXPIRES_AT_UTC", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_HOLDS_RESERVATION_ID",
                table: "BOOKING_HOLDS",
                column: "RESERVATION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_HOLDS_TENANT_ID",
                table: "BOOKING_HOLDS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_HOLDS_TENANT_ID_IDEMPOTENCY_KEY",
                table: "BOOKING_HOLDS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_IDEMPOTENCY_RECORDS_TENANT_ID",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_IDEMPOTENCY_RECORDS_TENANT_ID_OPERATION_NAME_KEY",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                columns: new[] { "TENANT_ID", "OPERATION_NAME", "KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_REQUESTS_RESERVATION_ID",
                table: "BOOKING_REQUESTS",
                column: "RESERVATION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_REQUESTS_TENANT_ID",
                table: "BOOKING_REQUESTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_STATUS_HISTORIES_RESERVATION_ID_CREATED_AT",
                table: "BOOKING_STATUS_HISTORIES",
                columns: new[] { "RESERVATION_ID", "CREATED_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_STATUS_HISTORIES_TENANT_ID",
                table: "BOOKING_STATUS_HISTORIES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_BOOKING_HOLD_ID",
                table: "CAPACITY_LEDGER_ENTRIES",
                column: "BOOKING_HOLD_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_RESERVATION_ID",
                table: "CAPACITY_LEDGER_ENTRIES",
                column: "RESERVATION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_RESOURCE_ID_BUCKET_START_UTC_CREATED_AT",
                table: "CAPACITY_LEDGER_ENTRIES",
                columns: new[] { "RESOURCE_ID", "BUCKET_START_UTC", "CREATED_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_TENANT_ID",
                table: "CAPACITY_LEDGER_ENTRIES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_RESERVATIONS_CUSTOMER_PARTY_ID",
                table: "RESERVATIONS",
                column: "CUSTOMER_PARTY_ID");

            migrationBuilder.CreateIndex(
                name: "IX_RESERVATIONS_RESOURCE_ID_STATUS_REQUESTED_START_UTC_REQUESTED_END_UTC",
                table: "RESERVATIONS",
                columns: new[] { "RESOURCE_ID", "STATUS", "REQUESTED_START_UTC", "REQUESTED_END_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_RESERVATIONS_TENANT_ID",
                table: "RESERVATIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_RESERVATIONS_TENANT_ID_RESERVATION_NUMBER",
                table: "RESERVATIONS",
                columns: new[] { "TENANT_ID", "RESERVATION_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RESERVATIONS_TENANT_ID_STATUS",
                table: "RESERVATIONS",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_CAPACITY_BUCKETS_RESOURCE_ID",
                table: "RESOURCE_CAPACITY_BUCKETS",
                column: "RESOURCE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_CAPACITY_BUCKETS_TENANT_ID",
                table: "RESOURCE_CAPACITY_BUCKETS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_CAPACITY_BUCKETS_TENANT_ID_RESOURCE_ID_BUCKET_START_UTC",
                table: "RESOURCE_CAPACITY_BUCKETS",
                columns: new[] { "TENANT_ID", "RESOURCE_ID", "BUCKET_START_UTC" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BOOKING_IDEMPOTENCY_RECORDS");

            migrationBuilder.DropTable(
                name: "BOOKING_STATUS_HISTORIES");

            migrationBuilder.DropTable(
                name: "CAPACITY_LEDGER_ENTRIES");

            migrationBuilder.DropTable(
                name: "RESOURCE_CAPACITY_BUCKETS");

            migrationBuilder.DropTable(
                name: "BOOKING_HOLDS");

            migrationBuilder.DropTable(
                name: "BOOKING_REQUESTS");

            migrationBuilder.DropTable(
                name: "RESERVATIONS");
        }
    }
}
