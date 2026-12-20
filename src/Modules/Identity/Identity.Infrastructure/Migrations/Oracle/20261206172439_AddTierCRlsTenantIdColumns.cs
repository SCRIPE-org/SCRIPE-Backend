using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTierCRlsTenantIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DEVICE_REGISTRATIONS_DEVICE_IDENTIFIER",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS"
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "IDENTITY",
                table: "OTP_CODES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_scope_grants_tenant_id",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_tenant_id",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_otp_codes_tenant_id",
                schema: "IDENTITY",
                table: "OTP_CODES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_dev_regs_tenant_device",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                columns: new[] { "TENANT_ID", "DEVICE_IDENTIFIER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_dev_regs_tenant_id",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_passkeys_tenant_id",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                column: "TENANT_ID"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_scope_grants_tenant_id",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS"
            );

            migrationBuilder.DropIndex(
                name: "IX_refresh_tokens_tenant_id",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS"
            );

            migrationBuilder.DropIndex(
                name: "IX_otp_codes_tenant_id",
                schema: "IDENTITY",
                table: "OTP_CODES"
            );

            migrationBuilder.DropIndex(
                name: "IX_dev_regs_tenant_device",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS"
            );

            migrationBuilder.DropIndex(
                name: "IX_dev_regs_tenant_id",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS"
            );

            migrationBuilder.DropIndex(
                name: "IX_admin_passkeys_tenant_id",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS"
            );

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS"
            );

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS"
            );

            migrationBuilder.DropColumn(name: "TENANT_ID", schema: "IDENTITY", table: "OTP_CODES");

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS"
            );

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DEVICE_REGISTRATIONS_DEVICE_IDENTIFIER",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                column: "DEVICE_IDENTIFIER",
                unique: true
            );
        }
    }
}
