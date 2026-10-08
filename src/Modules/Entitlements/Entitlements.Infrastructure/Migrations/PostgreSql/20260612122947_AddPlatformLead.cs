using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddPlatformLead type.
    /// </summary>
    public partial class AddPlatformLead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlatformLeads",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    contact_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    edition_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    message = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    requested_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    converted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    converted_to_tenant_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    assigned_to_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformLeads", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_email",
                table: "PlatformLeads",
                column: "email");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_email_company_name_requested_at",
                table: "PlatformLeads",
                columns: new[] { "email", "company_name", "requested_at" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_requested_at",
                table: "PlatformLeads",
                column: "requested_at");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_status",
                table: "PlatformLeads",
                column: "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlatformLeads");
        }
    }
}
