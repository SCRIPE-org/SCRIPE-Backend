using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Sprint7_AthleteIdentity_MultiSport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "membership_number",
                schema: "academy",
                table: "Athletes",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "phone_number",
                schema: "academy",
                table: "Athletes",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "qr_code_token",
                schema: "academy",
                table: "Athletes",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "AthleteNumberSequences",
                schema: "academy",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    last_number = table.Column<int>(type: "integer", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AthleteNumberSequences", x => x.tenant_id);
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantSports",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    sport_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_active = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: true
                    ),
                    enabled_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    disabled_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: false
                    ),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantSports", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_qr_code_token",
                schema: "academy",
                table: "Athletes",
                column: "qr_code_token"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_tenant_id_membership_number",
                schema: "academy",
                table: "Athletes",
                columns: new[] { "tenant_id", "membership_number" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSports_tenant_id_is_active",
                schema: "academy",
                table: "TenantSports",
                columns: new[] { "tenant_id", "is_active" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSports_tenant_id_sport_id",
                schema: "academy",
                table: "TenantSports",
                columns: new[] { "tenant_id", "sport_id" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AthleteNumberSequences", schema: "academy");

            migrationBuilder.DropTable(name: "TenantSports", schema: "academy");

            migrationBuilder.DropIndex(
                name: "IX_Athletes_qr_code_token",
                schema: "academy",
                table: "Athletes"
            );

            migrationBuilder.DropIndex(
                name: "IX_Athletes_tenant_id_membership_number",
                schema: "academy",
                table: "Athletes"
            );

            migrationBuilder.DropColumn(
                name: "membership_number",
                schema: "academy",
                table: "Athletes"
            );

            migrationBuilder.DropColumn(name: "phone_number", schema: "academy", table: "Athletes");

            migrationBuilder.DropColumn(
                name: "qr_code_token",
                schema: "academy",
                table: "Athletes"
            );
        }
    }
}
