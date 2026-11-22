using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddIdempotencyReceipts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "SCOPES",
                schema: "INTEGRATIONS",
                table: "API_KEYS",
                type: "VARCHAR2(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB"
            );

            migrationBuilder.AlterColumn<string>(
                name: "PREVIOUS_SCOPES",
                schema: "INTEGRATIONS",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                type: "VARCHAR2(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB"
            );

            migrationBuilder.AlterColumn<string>(
                name: "NEW_SCOPES",
                schema: "INTEGRATIONS",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                type: "VARCHAR2(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB"
            );

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "INTEGRATIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTOR_KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    OPERATION = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    KEY_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    PAYLOAD_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    STATUS = table.Column<short>(type: "NUMBER(5)", nullable: false),
                    SNAPSHOT_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    IS_ENCRYPTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    COMPLETED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LEASE_EXPIRES_AT_UTC = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IDEMPOTENCY_RECEIPTS", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "INTEGRATIONS",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC"
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "INTEGRATIONS",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "IDEMPOTENCY_RECEIPTS", schema: "INTEGRATIONS");

            migrationBuilder.AlterColumn<string>(
                name: "SCOPES",
                schema: "INTEGRATIONS",
                table: "API_KEYS",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(2000)",
                oldMaxLength: 2000
            );

            migrationBuilder.AlterColumn<string>(
                name: "PREVIOUS_SCOPES",
                schema: "INTEGRATIONS",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(2000)",
                oldMaxLength: 2000
            );

            migrationBuilder.AlterColumn<string>(
                name: "NEW_SCOPES",
                schema: "INTEGRATIONS",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(2000)",
                oldMaxLength: 2000
            );
        }
    }
}
