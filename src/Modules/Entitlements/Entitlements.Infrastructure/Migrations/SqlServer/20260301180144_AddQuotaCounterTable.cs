using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddQuotaCounterTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "QuotaCounters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResourceType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Used = table.Column<int>(type: "int", nullable: false),
                    Reserved = table.Column<int>(type: "int", nullable: false),
                    Max = table.Column<int>(type: "int", nullable: false),
                    PoolRootTenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PoolMax = table.Column<int>(type: "int", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuotaCounters", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_IsDeleted",
                table: "QuotaCounters",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_PoolRootTenantId",
                table: "QuotaCounters",
                column: "PoolRootTenantId");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_PoolRootTenantId_ResourceType_IsDeleted",
                table: "QuotaCounters",
                columns: new[] { "PoolRootTenantId", "ResourceType", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_TenantId",
                table: "QuotaCounters",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_TenantId_ResourceType",
                table: "QuotaCounters",
                columns: new[] { "TenantId", "ResourceType" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QuotaCounters");
        }
    }
}
