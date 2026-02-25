using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddBundleEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Bundles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Scope = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CreatedByTenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    IsRetired = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_Bundles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BundleFeatureRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BundleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FeatureName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BundleFeatureRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BundleFeatureRules_Bundles_BundleId",
                        column: x => x.BundleId,
                        principalTable: "Bundles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BundlePermissionRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BundleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PermissionCode = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Mode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BundlePermissionRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BundlePermissionRules_Bundles_BundleId",
                        column: x => x.BundleId,
                        principalTable: "Bundles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EditionBundles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EditionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BundleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EditionBundles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EditionBundles_Bundles_BundleId",
                        column: x => x.BundleId,
                        principalTable: "Bundles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EditionBundles_Editions_EditionId",
                        column: x => x.EditionId,
                        principalTable: "Editions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BundleFeatureRules_BundleId",
                table: "BundleFeatureRules",
                column: "BundleId");

            migrationBuilder.CreateIndex(
                name: "IX_BundleFeatureRules_BundleId_FeatureName",
                table: "BundleFeatureRules",
                columns: new[] { "BundleId", "FeatureName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BundleFeatureRules_IsDeleted",
                table: "BundleFeatureRules",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_BundlePermissionRules_BundleId",
                table: "BundlePermissionRules",
                column: "BundleId");

            migrationBuilder.CreateIndex(
                name: "IX_BundlePermissionRules_BundleId_PermissionCode",
                table: "BundlePermissionRules",
                columns: new[] { "BundleId", "PermissionCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BundlePermissionRules_IsDeleted",
                table: "BundlePermissionRules",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_CreatedByTenantId",
                table: "Bundles",
                column: "CreatedByTenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_IsDeleted",
                table: "Bundles",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_IsRetired",
                table: "Bundles",
                column: "IsRetired");

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_Name",
                table: "Bundles",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_Scope",
                table: "Bundles",
                column: "Scope");

            migrationBuilder.CreateIndex(
                name: "IX_EditionBundles_BundleId",
                table: "EditionBundles",
                column: "BundleId");

            migrationBuilder.CreateIndex(
                name: "IX_EditionBundles_EditionId",
                table: "EditionBundles",
                column: "EditionId");

            migrationBuilder.CreateIndex(
                name: "IX_EditionBundles_EditionId_BundleId",
                table: "EditionBundles",
                columns: new[] { "EditionId", "BundleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionBundles_IsDeleted",
                table: "EditionBundles",
                column: "IsDeleted");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BundleFeatureRules");

            migrationBuilder.DropTable(
                name: "BundlePermissionRules");

            migrationBuilder.DropTable(
                name: "EditionBundles");

            migrationBuilder.DropTable(
                name: "Bundles");
        }
    }
}
