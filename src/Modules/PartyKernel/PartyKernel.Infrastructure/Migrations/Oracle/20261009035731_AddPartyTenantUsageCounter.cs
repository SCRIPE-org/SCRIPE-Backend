using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddPartyTenantUsageCounter : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PARTY_TENANT_USAGES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REVISION = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_PARTY_TENANT_USAGES", x => x.ID);
                    table.CheckConstraint("CK_party_tenant_usages_used_nonnegative", "used >= 0");
                });

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_TENANT_USAGES_TENANT_ID",
                table: "PARTY_TENANT_USAGES",
                column: "TENANT_ID",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PARTY_TENANT_USAGES");
        }
    }
}
