using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class UpdateEntitiesInheritance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "WEBAUTHNCHALLENGES",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "WEBAUTHNCHALLENGES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "WEBAUTHNCHALLENGES",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "WEBAUTHNCHALLENGES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "THEMEAPPLYLOGS",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "THEMEAPPLYLOGS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "THEMEAPPLYLOGS",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "THEMEAPPLYLOGS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "SETTINGSAUDITLOGS",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "SETTINGSAUDITLOGS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "SETTINGSAUDITLOGS",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "SETTINGSAUDITLOGS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "REFRESHTOKENS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "REFRESHTOKENS",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "REFRESHTOKENS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "PERMISSIONS",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "PERMISSIONS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "PERMISSIONS",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "PERMISSIONS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "OTPCODES",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "OTPCODES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "OTPCODES",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "OTPCODES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "EXTERNALLOGINS",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "EXTERNALLOGINS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "EXTERNALLOGINS",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "EXTERNALLOGINS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "ADMINWORKSPACEPINS",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "ADMINWORKSPACEPINS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DELETEDAT",
                table: "ADMINWORKSPACEPINS",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DELETEDBY",
                table: "ADMINWORKSPACEPINS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ISACTIVE",
                table: "ADMINWORKSPACEPINS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ISDELETED",
                table: "ADMINWORKSPACEPINS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "ADMINWORKSPACEPINS",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "ADMINWORKSPACEPINS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NOTES",
                table: "ADMINWORKSPACEPINS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "WEBAUTHNCHALLENGES");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "WEBAUTHNCHALLENGES");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "WEBAUTHNCHALLENGES");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "WEBAUTHNCHALLENGES");

            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "THEMEAPPLYLOGS");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "THEMEAPPLYLOGS");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "THEMEAPPLYLOGS");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "THEMEAPPLYLOGS");

            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "SETTINGSAUDITLOGS");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "SETTINGSAUDITLOGS");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "SETTINGSAUDITLOGS");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "SETTINGSAUDITLOGS");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "REFRESHTOKENS");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "REFRESHTOKENS");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "REFRESHTOKENS");

            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "PERMISSIONS");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "PERMISSIONS");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "PERMISSIONS");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "PERMISSIONS");

            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "OTPCODES");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "OTPCODES");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "OTPCODES");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "OTPCODES");

            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "EXTERNALLOGINS");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "EXTERNALLOGINS");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "EXTERNALLOGINS");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "EXTERNALLOGINS");

            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropColumn(
                name: "DELETEDAT",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropColumn(
                name: "DELETEDBY",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropColumn(
                name: "ISACTIVE",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropColumn(
                name: "ISDELETED",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropColumn(
                name: "NOTES",
                table: "ADMINWORKSPACEPINS");
        }
    }
}
