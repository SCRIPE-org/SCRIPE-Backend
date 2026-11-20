using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddQuotaReservationLeases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "quota_reservation_leases",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESOURCE_TYPE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    RESERVED_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONFIRMED_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CORRELATION_KEY = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    RECONCILED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_quota_reservation_leases", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_quota_reservation_leases_STATUS_EXPIRES_AT_UTC",
                schema: "ENTITLEMENTS",
                table: "quota_reservation_leases",
                columns: new[] { "STATUS", "EXPIRES_AT_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_quota_reservation_leases_TENANT_ID_CORRELATION_KEY",
                schema: "ENTITLEMENTS",
                table: "quota_reservation_leases",
                columns: new[] { "TENANT_ID", "CORRELATION_KEY" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "quota_reservation_leases", schema: "ENTITLEMENTS");
        }
    }
}
