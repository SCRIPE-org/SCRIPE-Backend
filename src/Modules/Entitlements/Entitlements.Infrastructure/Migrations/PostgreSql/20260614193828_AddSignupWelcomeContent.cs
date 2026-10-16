using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddSignupWelcomeContent type.
    /// </summary>
    public partial class AddSignupWelcomeContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SignupCustomerLogos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    asset_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_real_data = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignupCustomerLogos", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "SignupTrustMarks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    label_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    label_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    icon_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    asset_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_real_data = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignupTrustMarks", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "SignupWelcomeContents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    headline_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    headline_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    subcopy_en = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    subcopy_ar = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    cta_label_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    cta_label_ar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    trusted_by_count = table.Column<int>(type: "integer", nullable: false),
                    trusted_by_label_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    trusted_by_label_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignupWelcomeContents", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SignupCustomerLogos_is_deleted",
                table: "SignupCustomerLogos",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_SignupCustomerLogos_key",
                table: "SignupCustomerLogos",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SignupCustomerLogos_sort_order",
                table: "SignupCustomerLogos",
                column: "sort_order");

            migrationBuilder.CreateIndex(
                name: "IX_SignupTrustMarks_is_deleted",
                table: "SignupTrustMarks",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_SignupTrustMarks_key",
                table: "SignupTrustMarks",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SignupTrustMarks_sort_order",
                table: "SignupTrustMarks",
                column: "sort_order");

            migrationBuilder.CreateIndex(
                name: "IX_SignupWelcomeContents_is_deleted",
                table: "SignupWelcomeContents",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_SignupWelcomeContents_key",
                table: "SignupWelcomeContents",
                column: "key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SignupCustomerLogos");

            migrationBuilder.DropTable(
                name: "SignupTrustMarks");

            migrationBuilder.DropTable(
                name: "SignupWelcomeContents");
        }
    }
}
