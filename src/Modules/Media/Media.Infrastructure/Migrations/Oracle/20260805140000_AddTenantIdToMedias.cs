using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddTenantIdToMedias type.
    /// </summary>
    public partial class AddTenantIdToMedias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                table: "MEDIAS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MEDIAS_TENANT_ID",
                table: "MEDIAS",
                column: "TENANT_ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MEDIAS_TENANT_ID",
                table: "MEDIAS");

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                table: "MEDIAS");
        }
    }
}
