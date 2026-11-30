using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.SqlServer
{
    public partial class Sprint7_AthleteIdentity_MultiSport : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MembershipNumber",
                schema: "academy",
                table: "Athletes",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "PhoneNumber",
                schema: "academy",
                table: "Athletes",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "QrCodeToken",
                schema: "academy",
                table: "Athletes",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "AthleteNumberSequences",
                schema: "academy",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LastNumber = table.Column<int>(type: "int", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AthleteNumberSequences", x => x.TenantId);
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantSports",
                schema: "academy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SportId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnabledAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DisabledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantSports", x => x.Id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_QrCodeToken",
                schema: "academy",
                table: "Athletes",
                column: "QrCodeToken"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_TenantId_MembershipNumber",
                schema: "academy",
                table: "Athletes",
                columns: new[] { "TenantId", "MembershipNumber" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSports_TenantId_IsActive",
                schema: "academy",
                table: "TenantSports",
                columns: new[] { "TenantId", "IsActive" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSports_TenantId_SportId",
                schema: "academy",
                table: "TenantSports",
                columns: new[] { "TenantId", "SportId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AthleteNumberSequences", schema: "academy");
            migrationBuilder.DropTable(name: "TenantSports", schema: "academy");
            migrationBuilder.DropIndex(
                name: "IX_Athletes_QrCodeToken",
                schema: "academy",
                table: "Athletes"
            );
            migrationBuilder.DropIndex(
                name: "IX_Athletes_TenantId_MembershipNumber",
                schema: "academy",
                table: "Athletes"
            );
            migrationBuilder.DropColumn(
                name: "MembershipNumber",
                schema: "academy",
                table: "Athletes"
            );
            migrationBuilder.DropColumn(name: "PhoneNumber", schema: "academy", table: "Athletes");
            migrationBuilder.DropColumn(name: "QrCodeToken", schema: "academy", table: "Athletes");
        }
    }
}
