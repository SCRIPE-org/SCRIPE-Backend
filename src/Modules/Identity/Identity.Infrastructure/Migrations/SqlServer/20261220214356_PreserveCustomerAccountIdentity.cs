using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DeviceRegistrations_Users_UserId",
                schema: "identity",
                table: "DeviceRegistrations"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_ExternalLogins_Users_UserId",
                schema: "identity",
                table: "ExternalLogins"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_OtpCodes_Users_UserId",
                schema: "identity",
                table: "OtpCodes"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_RefreshTokens_Users_UserId",
                schema: "identity",
                table: "RefreshTokens"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Tenants_TenantId",
                schema: "identity",
                table: "Users"
            );

            migrationBuilder.DropPrimaryKey(name: "PK_Users", schema: "identity", table: "Users");

            migrationBuilder.RenameTable(
                name: "Users",
                schema: "identity",
                newName: "CustomerAccounts",
                newSchema: "identity"
            );

            migrationBuilder.AddPrimaryKey(
                name: "PK_CustomerAccounts",
                schema: "identity",
                table: "CustomerAccounts",
                column: "Id"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerAccounts_Tenants_TenantId",
                schema: "identity",
                table: "CustomerAccounts",
                column: "TenantId",
                principalSchema: "identity",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict
            );

            migrationBuilder.RenameIndex(
                name: "IX_Users_Email",
                schema: "identity",
                table: "CustomerAccounts",
                newName: "IX_CustomerAccounts_Email"
            );

            migrationBuilder.RenameIndex(
                name: "IX_Users_IsDeleted",
                schema: "identity",
                table: "CustomerAccounts",
                newName: "IX_CustomerAccounts_IsDeleted"
            );

            migrationBuilder.RenameIndex(
                name: "IX_Users_PhoneNumber",
                schema: "identity",
                table: "CustomerAccounts",
                newName: "IX_CustomerAccounts_PhoneNumber"
            );

            migrationBuilder.RenameIndex(
                name: "IX_Users_TenantId",
                schema: "identity",
                table: "CustomerAccounts",
                newName: "IX_CustomerAccounts_TenantId"
            );

            migrationBuilder.RenameIndex(
                name: "IX_Users_TenantId_IsActive_IsDeleted",
                schema: "identity",
                table: "CustomerAccounts",
                newName: "IX_CustomerAccounts_TenantId_IsActive_IsDeleted"
            );

            migrationBuilder.RenameIndex(
                name: "IX_Users_Username",
                schema: "identity",
                table: "CustomerAccounts",
                newName: "IX_CustomerAccounts_Username"
            );

            migrationBuilder.RenameColumn(
                name: "UserId",
                schema: "identity",
                table: "RefreshTokens",
                newName: "CustomerAccountId"
            );

            migrationBuilder.RenameIndex(
                name: "IX_RefreshTokens_UserId",
                schema: "identity",
                table: "RefreshTokens",
                newName: "IX_RefreshTokens_CustomerAccountId"
            );

            migrationBuilder.RenameColumn(
                name: "UserId",
                schema: "identity",
                table: "OtpCodes",
                newName: "CustomerAccountId"
            );

            migrationBuilder.RenameIndex(
                name: "IX_OtpCodes_UserId",
                schema: "identity",
                table: "OtpCodes",
                newName: "IX_OtpCodes_CustomerAccountId"
            );

            migrationBuilder.RenameColumn(
                name: "EnabledForUsers",
                schema: "identity",
                table: "IdentityProviders",
                newName: "EnabledForCustomerAccounts"
            );

            migrationBuilder.RenameIndex(
                name: "IX_IdentityProviders_EnabledForUsers",
                schema: "identity",
                table: "IdentityProviders",
                newName: "IX_IdentityProviders_EnabledForCustomerAccounts"
            );

            migrationBuilder.RenameColumn(
                name: "UserId",
                schema: "identity",
                table: "ExternalLogins",
                newName: "CustomerAccountId"
            );

            migrationBuilder.RenameIndex(
                name: "IX_ExternalLogins_UserId",
                schema: "identity",
                table: "ExternalLogins",
                newName: "IX_ExternalLogins_CustomerAccountId"
            );

            migrationBuilder.RenameColumn(
                name: "UserId",
                schema: "identity",
                table: "DeviceRegistrations",
                newName: "CustomerAccountId"
            );

            migrationBuilder.RenameIndex(
                name: "IX_DeviceRegistrations_UserId",
                schema: "identity",
                table: "DeviceRegistrations",
                newName: "IX_DeviceRegistrations_CustomerAccountId"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_DeviceRegistrations_CustomerAccounts_CustomerAccountId",
                schema: "identity",
                table: "DeviceRegistrations",
                column: "CustomerAccountId",
                principalSchema: "identity",
                principalTable: "CustomerAccounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade
            );

            migrationBuilder.AddForeignKey(
                name: "FK_ExternalLogins_CustomerAccounts_CustomerAccountId",
                schema: "identity",
                table: "ExternalLogins",
                column: "CustomerAccountId",
                principalSchema: "identity",
                principalTable: "CustomerAccounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade
            );

            migrationBuilder.AddForeignKey(
                name: "FK_OtpCodes_CustomerAccounts_CustomerAccountId",
                schema: "identity",
                table: "OtpCodes",
                column: "CustomerAccountId",
                principalSchema: "identity",
                principalTable: "CustomerAccounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade
            );

            migrationBuilder.AddForeignKey(
                name: "FK_RefreshTokens_CustomerAccounts_CustomerAccountId",
                schema: "identity",
                table: "RefreshTokens",
                column: "CustomerAccountId",
                principalSchema: "identity",
                principalTable: "CustomerAccounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DeviceRegistrations_CustomerAccounts_CustomerAccountId",
                schema: "identity",
                table: "DeviceRegistrations"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_ExternalLogins_CustomerAccounts_CustomerAccountId",
                schema: "identity",
                table: "ExternalLogins"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_OtpCodes_CustomerAccounts_CustomerAccountId",
                schema: "identity",
                table: "OtpCodes"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_RefreshTokens_CustomerAccounts_CustomerAccountId",
                schema: "identity",
                table: "RefreshTokens"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_CustomerAccounts_Tenants_TenantId",
                schema: "identity",
                table: "CustomerAccounts"
            );

            migrationBuilder.DropPrimaryKey(
                name: "PK_CustomerAccounts",
                schema: "identity",
                table: "CustomerAccounts"
            );

            migrationBuilder.RenameTable(
                name: "CustomerAccounts",
                schema: "identity",
                newName: "Users",
                newSchema: "identity"
            );

            migrationBuilder.AddPrimaryKey(
                name: "PK_Users",
                schema: "identity",
                table: "Users",
                column: "Id"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Tenants_TenantId",
                schema: "identity",
                table: "Users",
                column: "TenantId",
                principalSchema: "identity",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict
            );

            migrationBuilder.RenameIndex(
                name: "IX_CustomerAccounts_Email",
                schema: "identity",
                table: "Users",
                newName: "IX_Users_Email"
            );

            migrationBuilder.RenameIndex(
                name: "IX_CustomerAccounts_IsDeleted",
                schema: "identity",
                table: "Users",
                newName: "IX_Users_IsDeleted"
            );

            migrationBuilder.RenameIndex(
                name: "IX_CustomerAccounts_PhoneNumber",
                schema: "identity",
                table: "Users",
                newName: "IX_Users_PhoneNumber"
            );

            migrationBuilder.RenameIndex(
                name: "IX_CustomerAccounts_TenantId",
                schema: "identity",
                table: "Users",
                newName: "IX_Users_TenantId"
            );

            migrationBuilder.RenameIndex(
                name: "IX_CustomerAccounts_TenantId_IsActive_IsDeleted",
                schema: "identity",
                table: "Users",
                newName: "IX_Users_TenantId_IsActive_IsDeleted"
            );

            migrationBuilder.RenameIndex(
                name: "IX_CustomerAccounts_Username",
                schema: "identity",
                table: "Users",
                newName: "IX_Users_Username"
            );

            migrationBuilder.RenameColumn(
                name: "CustomerAccountId",
                schema: "identity",
                table: "RefreshTokens",
                newName: "UserId"
            );

            migrationBuilder.RenameIndex(
                name: "IX_RefreshTokens_CustomerAccountId",
                schema: "identity",
                table: "RefreshTokens",
                newName: "IX_RefreshTokens_UserId"
            );

            migrationBuilder.RenameColumn(
                name: "CustomerAccountId",
                schema: "identity",
                table: "OtpCodes",
                newName: "UserId"
            );

            migrationBuilder.RenameIndex(
                name: "IX_OtpCodes_CustomerAccountId",
                schema: "identity",
                table: "OtpCodes",
                newName: "IX_OtpCodes_UserId"
            );

            migrationBuilder.RenameColumn(
                name: "EnabledForCustomerAccounts",
                schema: "identity",
                table: "IdentityProviders",
                newName: "EnabledForUsers"
            );

            migrationBuilder.RenameIndex(
                name: "IX_IdentityProviders_EnabledForCustomerAccounts",
                schema: "identity",
                table: "IdentityProviders",
                newName: "IX_IdentityProviders_EnabledForUsers"
            );

            migrationBuilder.RenameColumn(
                name: "CustomerAccountId",
                schema: "identity",
                table: "ExternalLogins",
                newName: "UserId"
            );

            migrationBuilder.RenameIndex(
                name: "IX_ExternalLogins_CustomerAccountId",
                schema: "identity",
                table: "ExternalLogins",
                newName: "IX_ExternalLogins_UserId"
            );

            migrationBuilder.RenameColumn(
                name: "CustomerAccountId",
                schema: "identity",
                table: "DeviceRegistrations",
                newName: "UserId"
            );

            migrationBuilder.RenameIndex(
                name: "IX_DeviceRegistrations_CustomerAccountId",
                schema: "identity",
                table: "DeviceRegistrations",
                newName: "IX_DeviceRegistrations_UserId"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_DeviceRegistrations_Users_UserId",
                schema: "identity",
                table: "DeviceRegistrations",
                column: "UserId",
                principalSchema: "identity",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade
            );

            migrationBuilder.AddForeignKey(
                name: "FK_ExternalLogins_Users_UserId",
                schema: "identity",
                table: "ExternalLogins",
                column: "UserId",
                principalSchema: "identity",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade
            );

            migrationBuilder.AddForeignKey(
                name: "FK_OtpCodes_Users_UserId",
                schema: "identity",
                table: "OtpCodes",
                column: "UserId",
                principalSchema: "identity",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade
            );

            migrationBuilder.AddForeignKey(
                name: "FK_RefreshTokens_Users_UserId",
                schema: "identity",
                table: "RefreshTokens",
                column: "UserId",
                principalSchema: "identity",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade
            );
        }
    }
}
