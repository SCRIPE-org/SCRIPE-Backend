using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddFieldValueSnapshot type.
    /// </summary>
    public partial class AddFieldValueSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FIELD_VALUE_SNAPSHOTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    JOB_RUN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENTITY_FIELD_VALUE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIELD_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRIOR_STATE_JSON = table.Column<string>(type: "CLOB", nullable: false),
                    CAPTURED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_FIELD_VALUE_SNAPSHOTS", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VALUE_SNAPSHOTS_EXPIRES_AT_UTC",
                table: "FIELD_VALUE_SNAPSHOTS",
                column: "EXPIRES_AT_UTC");

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VALUE_SNAPSHOTS_JOB_RUN_ID",
                table: "FIELD_VALUE_SNAPSHOTS",
                column: "JOB_RUN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VALUE_SNAPSHOTS_TENANT_ID",
                table: "FIELD_VALUE_SNAPSHOTS",
                column: "TENANT_ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FIELD_VALUE_SNAPSHOTS");
        }
    }
}
