using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.Oracle
{
    public partial class Sprint7_AthleteIdentity_MultiSport : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MEMBERSHIP_NUMBER",
                schema: "ACADEMY",
                table: "Athletes",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "PHONE_NUMBER",
                schema: "ACADEMY",
                table: "Athletes",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "QR_CODE_TOKEN",
                schema: "ACADEMY",
                table: "Athletes",
                type: "VARCHAR2(64)",
                maxLength: 64,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "AthleteNumberSequences",
                schema: "ACADEMY",
                columns: table => new
                {
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LAST_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AthleteNumberSequences", x => x.TENANT_ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantSports",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SPORT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENABLED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    DISABLED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: true
                    ),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantSports", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_QR_CODE_TOKEN",
                schema: "ACADEMY",
                table: "Athletes",
                column: "QR_CODE_TOKEN"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_TENANT_ID_MEMBERSHIP_NUMBER",
                schema: "ACADEMY",
                table: "Athletes",
                columns: new[] { "TENANT_ID", "MEMBERSHIP_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSports_TENANT_ID_IS_ACTIVE",
                schema: "ACADEMY",
                table: "TenantSports",
                columns: new[] { "TENANT_ID", "IS_ACTIVE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSports_TENANT_ID_SPORT_ID",
                schema: "ACADEMY",
                table: "TenantSports",
                columns: new[] { "TENANT_ID", "SPORT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AthleteNumberSequences", schema: "ACADEMY");
            migrationBuilder.DropTable(name: "TenantSports", schema: "ACADEMY");
            migrationBuilder.DropIndex(
                name: "IX_Athletes_QR_CODE_TOKEN",
                schema: "ACADEMY",
                table: "Athletes"
            );
            migrationBuilder.DropIndex(
                name: "IX_Athletes_TENANT_ID_MEMBERSHIP_NUMBER",
                schema: "ACADEMY",
                table: "Athletes"
            );
            migrationBuilder.DropColumn(
                name: "MEMBERSHIP_NUMBER",
                schema: "ACADEMY",
                table: "Athletes"
            );
            migrationBuilder.DropColumn(name: "PHONE_NUMBER", schema: "ACADEMY", table: "Athletes");
            migrationBuilder.DropColumn(
                name: "QR_CODE_TOKEN",
                schema: "ACADEMY",
                table: "Athletes"
            );
        }
    }
}
