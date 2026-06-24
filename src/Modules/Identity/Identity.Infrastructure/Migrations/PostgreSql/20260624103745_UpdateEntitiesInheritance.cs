using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class UpdateEntitiesInheritance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "web_authn_challenges",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "web_authn_challenges",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "web_authn_challenges",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "web_authn_challenges",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "theme_apply_logs",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "theme_apply_logs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "theme_apply_logs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "theme_apply_logs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "settings_audit_logs",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "settings_audit_logs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "settings_audit_logs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "settings_audit_logs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "refresh_tokens",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "refresh_tokens",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "refresh_tokens",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "permissions",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "permissions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "permissions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "permissions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "otp_codes",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "otp_codes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "otp_codes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "otp_codes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "external_logins",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "external_logins",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "external_logins",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "external_logins",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "admin_workspace_pins",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "admin_workspace_pins",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_at",
                table: "admin_workspace_pins",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "deleted_by",
                table: "admin_workspace_pins",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "admin_workspace_pins",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_deleted",
                table: "admin_workspace_pins",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "admin_workspace_pins",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "admin_workspace_pins",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "notes",
                table: "admin_workspace_pins",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "created_at",
                table: "web_authn_challenges");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "web_authn_challenges");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "web_authn_challenges");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "web_authn_challenges");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "theme_apply_logs");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "theme_apply_logs");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "theme_apply_logs");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "theme_apply_logs");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "settings_audit_logs");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "settings_audit_logs");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "settings_audit_logs");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "settings_audit_logs");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "refresh_tokens");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "refresh_tokens");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "refresh_tokens");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "permissions");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "permissions");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "permissions");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "permissions");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "otp_codes");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "otp_codes");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "otp_codes");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "otp_codes");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "external_logins");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "external_logins");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "external_logins");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "external_logins");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "admin_workspace_pins");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "admin_workspace_pins");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "admin_workspace_pins");

            migrationBuilder.DropColumn(
                name: "deleted_by",
                table: "admin_workspace_pins");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "admin_workspace_pins");

            migrationBuilder.DropColumn(
                name: "is_deleted",
                table: "admin_workspace_pins");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "admin_workspace_pins");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "admin_workspace_pins");

            migrationBuilder.DropColumn(
                name: "notes",
                table: "admin_workspace_pins");
        }
    }
}
