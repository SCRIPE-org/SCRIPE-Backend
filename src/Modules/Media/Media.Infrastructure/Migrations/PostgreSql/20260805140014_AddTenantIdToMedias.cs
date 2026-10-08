using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations.PostgreSql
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
                name: "tenant_id",
                table: "medias",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_medias_tenant_id",
                table: "medias",
                column: "tenant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_medias_tenant_id",
                table: "medias");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "medias");
        }
    }
}
