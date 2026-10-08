using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddOptionSetEntities type.
    /// </summary>
    public partial class AddOptionSetEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OptionSetVersionId",
                table: "FieldVersions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OptionSetItemId",
                table: "FieldOptions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OptionSets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StableKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LabelEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LabelAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsSystemManaged = table.Column<bool>(type: "bit", nullable: false),
                    ConcurrencyStamp = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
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
                    table.PrimaryKey("PK_OptionSets", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OptionSetVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OptionSetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConcurrencyStamp = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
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
                    table.PrimaryKey("PK_OptionSetVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OptionSetVersions_OptionSets_OptionSetId",
                        column: x => x.OptionSetId,
                        principalTable: "OptionSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OptionSetItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OptionSetVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LabelEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LabelAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Color = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IconKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ConcurrencyStamp = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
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
                    table.PrimaryKey("PK_OptionSetItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OptionSetItems_OptionSetVersions_OptionSetVersionId",
                        column: x => x.OptionSetVersionId,
                        principalTable: "OptionSetVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FieldVersions_OptionSetVersionId",
                table: "FieldVersions",
                column: "OptionSetVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_FieldOptions_FieldVersionId_OptionSetItemId",
                table: "FieldOptions",
                columns: new[] { "FieldVersionId", "OptionSetItemId" },
                unique: true,
                filter: "[OptionSetItemId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FieldOptions_OptionSetItemId",
                table: "FieldOptions",
                column: "OptionSetItemId");

            migrationBuilder.CreateIndex(
                name: "IX_OptionSetItems_OptionSetVersionId_Key",
                table: "OptionSetItems",
                columns: new[] { "OptionSetVersionId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OptionSetItems_TenantId",
                table: "OptionSetItems",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_OptionSets_TenantId",
                table: "OptionSets",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_OptionSets_TenantId_StableKey",
                table: "OptionSets",
                columns: new[] { "TenantId", "StableKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OptionSetVersions_OptionSetId_Status",
                table: "OptionSetVersions",
                columns: new[] { "OptionSetId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_OptionSetVersions_OptionSetId_VersionNumber",
                table: "OptionSetVersions",
                columns: new[] { "OptionSetId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OptionSetVersions_TenantId",
                table: "OptionSetVersions",
                column: "TenantId");

            migrationBuilder.AddForeignKey(
                name: "FK_FieldOptions_OptionSetItems_OptionSetItemId",
                table: "FieldOptions",
                column: "OptionSetItemId",
                principalTable: "OptionSetItems",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_FieldVersions_OptionSetVersions_OptionSetVersionId",
                table: "FieldVersions",
                column: "OptionSetVersionId",
                principalTable: "OptionSetVersions",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FieldOptions_OptionSetItems_OptionSetItemId",
                table: "FieldOptions");

            migrationBuilder.DropForeignKey(
                name: "FK_FieldVersions_OptionSetVersions_OptionSetVersionId",
                table: "FieldVersions");

            migrationBuilder.DropTable(
                name: "OptionSetItems");

            migrationBuilder.DropTable(
                name: "OptionSetVersions");

            migrationBuilder.DropTable(
                name: "OptionSets");

            migrationBuilder.DropIndex(
                name: "IX_FieldVersions_OptionSetVersionId",
                table: "FieldVersions");

            migrationBuilder.DropIndex(
                name: "IX_FieldOptions_FieldVersionId_OptionSetItemId",
                table: "FieldOptions");

            migrationBuilder.DropIndex(
                name: "IX_FieldOptions_OptionSetItemId",
                table: "FieldOptions");

            migrationBuilder.DropColumn(
                name: "OptionSetVersionId",
                table: "FieldVersions");

            migrationBuilder.DropColumn(
                name: "OptionSetItemId",
                table: "FieldOptions");
        }
    }
}
