using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddVenueOperationalDataScope type.
    /// </summary>
    public partial class AddVenueOperationalDataScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "VENUE_OPERATOR_SCOPE_MODE",
                table: "TENANT_SETTINGS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "OPERATIONAL_SCOPE_GRANTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TARGET_KIND = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    TARGET_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GRANTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    GRANTED_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_REVOKED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REVOKED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_OPERATIONAL_SCOPE_GRANTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OPERATIONAL_SCOPE_GRANTS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OPERATIONAL_SCOPE_GRANTS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_SCOPE_GRANTS_ADMIN_ID_TENANT_ID_TARGET_KIND_TARGET_ID_IS_REVOKED",
                table: "OPERATIONAL_SCOPE_GRANTS",
                columns: new[] { "ADMIN_ID", "TENANT_ID", "TARGET_KIND", "TARGET_ID", "IS_REVOKED" });

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_SCOPE_GRANTS_EXPIRES_AT",
                table: "OPERATIONAL_SCOPE_GRANTS",
                column: "EXPIRES_AT");

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_SCOPE_GRANTS_IS_DELETED",
                table: "OPERATIONAL_SCOPE_GRANTS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_SCOPE_GRANTS_TENANT_ID",
                table: "OPERATIONAL_SCOPE_GRANTS",
                column: "TENANT_ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OPERATIONAL_SCOPE_GRANTS");

            migrationBuilder.DropColumn(
                name: "VENUE_OPERATOR_SCOPE_MODE",
                table: "TENANT_SETTINGS");

        }
    }
}
