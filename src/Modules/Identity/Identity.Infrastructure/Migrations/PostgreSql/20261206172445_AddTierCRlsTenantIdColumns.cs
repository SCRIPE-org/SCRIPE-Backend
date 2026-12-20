using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddTierCRlsTenantIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_device_registrations_device_identifier",
                schema: "identity",
                table: "device_registrations"
            );

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "identity",
                table: "scope_grants",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "identity",
                table: "refresh_tokens",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "identity",
                table: "otp_codes",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "identity",
                table: "device_registrations",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "identity",
                table: "admin_passkeys",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_scope_grants_tenant_id",
                schema: "identity",
                table: "scope_grants",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_tenant_id",
                schema: "identity",
                table: "refresh_tokens",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_otp_codes_tenant_id",
                schema: "identity",
                table: "otp_codes",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_dev_regs_platform_device",
                schema: "identity",
                table: "device_registrations",
                column: "device_identifier",
                unique: true,
                filter: "\"tenant_id\" IS NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_dev_regs_tenant_device",
                schema: "identity",
                table: "device_registrations",
                columns: new[] { "tenant_id", "device_identifier" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_dev_regs_tenant_id",
                schema: "identity",
                table: "device_registrations",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_passkeys_tenant_id",
                schema: "identity",
                table: "admin_passkeys",
                column: "tenant_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_scope_grants_tenant_id",
                schema: "identity",
                table: "scope_grants"
            );

            migrationBuilder.DropIndex(
                name: "IX_refresh_tokens_tenant_id",
                schema: "identity",
                table: "refresh_tokens"
            );

            migrationBuilder.DropIndex(
                name: "IX_otp_codes_tenant_id",
                schema: "identity",
                table: "otp_codes"
            );

            migrationBuilder.DropIndex(
                name: "IX_dev_regs_platform_device",
                schema: "identity",
                table: "device_registrations"
            );

            migrationBuilder.DropIndex(
                name: "IX_dev_regs_tenant_device",
                schema: "identity",
                table: "device_registrations"
            );

            migrationBuilder.DropIndex(
                name: "IX_dev_regs_tenant_id",
                schema: "identity",
                table: "device_registrations"
            );

            migrationBuilder.DropIndex(
                name: "IX_admin_passkeys_tenant_id",
                schema: "identity",
                table: "admin_passkeys"
            );

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "identity",
                table: "scope_grants"
            );

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "identity",
                table: "refresh_tokens"
            );

            migrationBuilder.DropColumn(name: "tenant_id", schema: "identity", table: "otp_codes");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "identity",
                table: "device_registrations"
            );

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "identity",
                table: "admin_passkeys"
            );

            migrationBuilder.CreateIndex(
                name: "IX_device_registrations_device_identifier",
                schema: "identity",
                table: "device_registrations",
                column: "device_identifier",
                unique: true
            );
        }
    }
}
