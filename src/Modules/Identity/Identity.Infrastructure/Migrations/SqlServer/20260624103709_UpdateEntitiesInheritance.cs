using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class UpdateEntitiesInheritance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "WebAuthnChallenges",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "WebAuthnChallenges",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "WebAuthnChallenges",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "WebAuthnChallenges",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "ThemeApplyLogs",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "ThemeApplyLogs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "ThemeApplyLogs",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "ThemeApplyLogs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "SettingsAuditLogs",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "SettingsAuditLogs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "SettingsAuditLogs",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "SettingsAuditLogs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "RefreshTokens",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "RefreshTokens",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "RefreshTokens",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Permissions",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "Permissions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "Permissions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "Permissions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "OtpCodes",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "OtpCodes",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "OtpCodes",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "OtpCodes",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "ExternalLogins",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "ExternalLogins",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "ExternalLogins",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "ExternalLogins",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "AdminWorkspacePins",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "AdminWorkspacePins",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "AdminWorkspacePins",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedBy",
                table: "AdminWorkspacePins",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "AdminWorkspacePins",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "AdminWorkspacePins",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "AdminWorkspacePins",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "AdminWorkspacePins",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "AdminWorkspacePins",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "WebAuthnChallenges");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "WebAuthnChallenges");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "WebAuthnChallenges");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "WebAuthnChallenges");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "ThemeApplyLogs");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "ThemeApplyLogs");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "ThemeApplyLogs");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "ThemeApplyLogs");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "SettingsAuditLogs");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "SettingsAuditLogs");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "SettingsAuditLogs");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "SettingsAuditLogs");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Permissions");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "Permissions");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "Permissions");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "Permissions");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "OtpCodes");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "OtpCodes");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "OtpCodes");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "OtpCodes");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "ExternalLogins");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "ExternalLogins");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "ExternalLogins");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "ExternalLogins");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "AdminWorkspacePins");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "AdminWorkspacePins");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "AdminWorkspacePins");

            migrationBuilder.DropColumn(
                name: "DeletedBy",
                table: "AdminWorkspacePins");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "AdminWorkspacePins");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "AdminWorkspacePins");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "AdminWorkspacePins");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "AdminWorkspacePins");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "AdminWorkspacePins");
        }
    }
}
