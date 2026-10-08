using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddValueTypeStorageAndMultiSelectOptions type.
    /// </summary>
    public partial class AddValueTypeStorageAndMultiSelectOptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "ValueDateOnly",
                table: "EntityFieldValues",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ValueLongText",
                table: "EntityFieldValues",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ValueTimeZoneId",
                table: "EntityFieldValues",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ValueDateOnly",
                table: "CustomFieldValues",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ValueLongText",
                table: "CustomFieldValues",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ValueTimeZoneId",
                table: "CustomFieldValues",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EntityFieldValueOptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EntityFieldValueId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FieldOptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    OptionLabelSnapshot = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_EntityFieldValueOptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EntityFieldValueOptions_EntityFieldValueId",
                        column: x => x.EntityFieldValueId,
                        principalTable: "EntityFieldValues",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EntityFieldValueOptions_FieldOptionId",
                        column: x => x.FieldOptionId,
                        principalTable: "FieldOptions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_EntityFieldValueId_FieldOptionId",
                table: "EntityFieldValueOptions",
                columns: new[] { "EntityFieldValueId", "FieldOptionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_FieldOptionId",
                table: "EntityFieldValueOptions",
                column: "FieldOptionId");

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_TenantId",
                table: "EntityFieldValueOptions",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EntityFieldValueOptions");

            migrationBuilder.DropColumn(
                name: "ValueDateOnly",
                table: "EntityFieldValues");

            migrationBuilder.DropColumn(
                name: "ValueLongText",
                table: "EntityFieldValues");

            migrationBuilder.DropColumn(
                name: "ValueTimeZoneId",
                table: "EntityFieldValues");

            migrationBuilder.DropColumn(
                name: "ValueDateOnly",
                table: "CustomFieldValues");

            migrationBuilder.DropColumn(
                name: "ValueLongText",
                table: "CustomFieldValues");

            migrationBuilder.DropColumn(
                name: "ValueTimeZoneId",
                table: "CustomFieldValues");
        }
    }
}
