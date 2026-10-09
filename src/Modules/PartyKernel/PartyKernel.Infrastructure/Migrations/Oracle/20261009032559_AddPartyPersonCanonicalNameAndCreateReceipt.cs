using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddPartyPersonCanonicalNameAndCreateReceipt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "LAST_NAME",
                table: "PARTY_PEOPLE",
                type: "VARCHAR2(150)",
                maxLength: 150,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(150)",
                oldMaxLength: 150);

            migrationBuilder.AlterColumn<string>(
                name: "FIRST_NAME",
                table: "PARTY_PEOPLE",
                type: "VARCHAR2(150)",
                maxLength: 150,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(150)",
                oldMaxLength: 150);

            migrationBuilder.AddColumn<string>(
                name: "FAMILY_NAME",
                table: "PARTY_PEOPLE",
                type: "VARCHAR2(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FULL_NAME",
                table: "PARTY_PEOPLE",
                type: "VARCHAR2(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GIVEN_NAME",
                table: "PARTY_PEOPLE",
                type: "VARCHAR2(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MIDDLE_NAMES",
                table: "PARTY_PEOPLE",
                type: "VARCHAR2(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PARTY_PERSON_CREATE_RECEIPTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    REQUEST_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_PARTY_PERSON_CREATE_RECEIPTS", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_PERSON_CREATE_RECEIPTS_TENANT_ID_KEY_HASH",
                table: "PARTY_PERSON_CREATE_RECEIPTS",
                columns: new[] { "TENANT_ID", "KEY_HASH" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException(
                "This additive migration cannot be reversed without discarding entered full names or fabricating legacy name values. Roll back the application and retain the expanded schema.");
        }
    }
}
