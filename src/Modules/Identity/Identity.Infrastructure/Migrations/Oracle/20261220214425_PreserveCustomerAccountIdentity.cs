using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DEVICE_REGISTRATIONS_USERS_USER_ID",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_EXTERNAL_LOGINS_USERS_USER_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_OTP_CODES_USERS_USER_ID",
                schema: "IDENTITY",
                table: "OTP_CODES"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_REFRESH_TOKENS_USERS_USER_ID",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_USERS_TENANTS_TENANT_ID",
                schema: "IDENTITY",
                table: "USERS"
            );

            migrationBuilder.DropPrimaryKey(name: "PK_USERS", schema: "IDENTITY", table: "USERS");

            // The provider omits the owner from RenameTable even with both schemas specified.
            // Qualify the source so a migration login cannot rename a different schema's table.
            migrationBuilder.Sql(
                "ALTER TABLE \"IDENTITY\".\"USERS\" RENAME TO \"CUSTOMER_ACCOUNTS\""
            );

            migrationBuilder.AddPrimaryKey(
                name: "PK_CUSTOMER_ACCOUNTS",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS",
                column: "ID"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_CUSTOMER_ACCOUNTS_TENANTS_TENANT_ID",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS",
                column: "TENANT_ID",
                principalSchema: "IDENTITY",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict
            );

            migrationBuilder.RenameIndex(
                name: "IX_USERS_EMAIL",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS",
                newName: "IX_CUSTOMER_ACCOUNTS_EMAIL"
            );

            migrationBuilder.RenameIndex(
                name: "IX_USERS_IS_DELETED",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS",
                newName: "IX_CUSTOMER_ACCOUNTS_IS_DELETED"
            );

            migrationBuilder.RenameIndex(
                name: "IX_USERS_PHONE_NUMBER",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS",
                newName: "IX_CUSTOMER_ACCOUNTS_PHONE_NUMBER"
            );

            migrationBuilder.RenameIndex(
                name: "IX_USERS_TENANT_ID",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS",
                newName: "IX_CUSTOMER_ACCOUNTS_TENANT_ID"
            );

            migrationBuilder.RenameIndex(
                name: "IX_USERS_TENANT_ID_IS_ACTIVE_IS_DELETED",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS",
                newName: "IX_CUSTOMER_ACCOUNTS_TENANT_ID_IS_ACTIVE_IS_DELETED"
            );

            migrationBuilder.RenameIndex(
                name: "IX_USERS_USERNAME",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS",
                newName: "IX_CUSTOMER_ACCOUNTS_USERNAME"
            );

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                newName: "CUSTOMER_ACCOUNT_ID"
            );

            migrationBuilder.RenameIndex(
                name: "IX_REFRESH_TOKENS_USER_ID",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                newName: "IX_REFRESH_TOKENS_CUSTOMER_ACCOUNT_ID"
            );

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                schema: "IDENTITY",
                table: "OTP_CODES",
                newName: "CUSTOMER_ACCOUNT_ID"
            );

            migrationBuilder.RenameIndex(
                name: "IX_OTP_CODES_USER_ID",
                schema: "IDENTITY",
                table: "OTP_CODES",
                newName: "IX_OTP_CODES_CUSTOMER_ACCOUNT_ID"
            );

            migrationBuilder.RenameColumn(
                name: "ENABLED_FOR_USERS",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                newName: "ENABLED_FOR_CUSTOMER_ACCOUNTS"
            );

            migrationBuilder.RenameIndex(
                name: "IX_IDENTITY_PROVIDERS_ENABLED_FOR_USERS",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                newName: "IX_IDENTITY_PROVIDERS_ENABLED_FOR_CUSTOMER_ACCOUNTS"
            );

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                newName: "CUSTOMER_ACCOUNT_ID"
            );

            migrationBuilder.RenameIndex(
                name: "IX_EXTERNAL_LOGINS_USER_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                newName: "IX_EXTERNAL_LOGINS_CUSTOMER_ACCOUNT_ID"
            );

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                newName: "CUSTOMER_ACCOUNT_ID"
            );

            migrationBuilder.RenameIndex(
                name: "IX_DEVICE_REGISTRATIONS_USER_ID",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                newName: "IX_DEVICE_REGISTRATIONS_CUSTOMER_ACCOUNT_ID"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_DEVICE_REGISTRATIONS_CUSTOMER_ACCOUNTS_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                column: "CUSTOMER_ACCOUNT_ID",
                principalSchema: "IDENTITY",
                principalTable: "CUSTOMER_ACCOUNTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade
            );

            migrationBuilder.AddForeignKey(
                name: "FK_EXTERNAL_LOGINS_CUSTOMER_ACCOUNTS_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                column: "CUSTOMER_ACCOUNT_ID",
                principalSchema: "IDENTITY",
                principalTable: "CUSTOMER_ACCOUNTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade
            );

            migrationBuilder.AddForeignKey(
                name: "FK_OTP_CODES_CUSTOMER_ACCOUNTS_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "OTP_CODES",
                column: "CUSTOMER_ACCOUNT_ID",
                principalSchema: "IDENTITY",
                principalTable: "CUSTOMER_ACCOUNTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade
            );

            migrationBuilder.AddForeignKey(
                name: "FK_REFRESH_TOKENS_CUSTOMER_ACCOUNTS_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                column: "CUSTOMER_ACCOUNT_ID",
                principalSchema: "IDENTITY",
                principalTable: "CUSTOMER_ACCOUNTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DEVICE_REGISTRATIONS_CUSTOMER_ACCOUNTS_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_EXTERNAL_LOGINS_CUSTOMER_ACCOUNTS_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_OTP_CODES_CUSTOMER_ACCOUNTS_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "OTP_CODES"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_REFRESH_TOKENS_CUSTOMER_ACCOUNTS_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_CUSTOMER_ACCOUNTS_TENANTS_TENANT_ID",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS"
            );

            migrationBuilder.DropPrimaryKey(
                name: "PK_CUSTOMER_ACCOUNTS",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS"
            );

            // The provider omits the owner from RenameTable even with both schemas specified.
            // Qualify the source so a migration login cannot rename a different schema's table.
            migrationBuilder.Sql(
                "ALTER TABLE \"IDENTITY\".\"CUSTOMER_ACCOUNTS\" RENAME TO \"USERS\""
            );

            migrationBuilder.AddPrimaryKey(
                name: "PK_USERS",
                schema: "IDENTITY",
                table: "USERS",
                column: "ID"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_USERS_TENANTS_TENANT_ID",
                schema: "IDENTITY",
                table: "USERS",
                column: "TENANT_ID",
                principalSchema: "IDENTITY",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict
            );

            migrationBuilder.RenameIndex(
                name: "IX_CUSTOMER_ACCOUNTS_EMAIL",
                schema: "IDENTITY",
                table: "USERS",
                newName: "IX_USERS_EMAIL"
            );

            migrationBuilder.RenameIndex(
                name: "IX_CUSTOMER_ACCOUNTS_IS_DELETED",
                schema: "IDENTITY",
                table: "USERS",
                newName: "IX_USERS_IS_DELETED"
            );

            migrationBuilder.RenameIndex(
                name: "IX_CUSTOMER_ACCOUNTS_PHONE_NUMBER",
                schema: "IDENTITY",
                table: "USERS",
                newName: "IX_USERS_PHONE_NUMBER"
            );

            migrationBuilder.RenameIndex(
                name: "IX_CUSTOMER_ACCOUNTS_TENANT_ID",
                schema: "IDENTITY",
                table: "USERS",
                newName: "IX_USERS_TENANT_ID"
            );

            migrationBuilder.RenameIndex(
                name: "IX_CUSTOMER_ACCOUNTS_TENANT_ID_IS_ACTIVE_IS_DELETED",
                schema: "IDENTITY",
                table: "USERS",
                newName: "IX_USERS_TENANT_ID_IS_ACTIVE_IS_DELETED"
            );

            migrationBuilder.RenameIndex(
                name: "IX_CUSTOMER_ACCOUNTS_USERNAME",
                schema: "IDENTITY",
                table: "USERS",
                newName: "IX_USERS_USERNAME"
            );

            migrationBuilder.RenameColumn(
                name: "CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                newName: "USER_ID"
            );

            migrationBuilder.RenameIndex(
                name: "IX_REFRESH_TOKENS_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                newName: "IX_REFRESH_TOKENS_USER_ID"
            );

            migrationBuilder.RenameColumn(
                name: "CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "OTP_CODES",
                newName: "USER_ID"
            );

            migrationBuilder.RenameIndex(
                name: "IX_OTP_CODES_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "OTP_CODES",
                newName: "IX_OTP_CODES_USER_ID"
            );

            migrationBuilder.RenameColumn(
                name: "ENABLED_FOR_CUSTOMER_ACCOUNTS",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                newName: "ENABLED_FOR_USERS"
            );

            migrationBuilder.RenameIndex(
                name: "IX_IDENTITY_PROVIDERS_ENABLED_FOR_CUSTOMER_ACCOUNTS",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                newName: "IX_IDENTITY_PROVIDERS_ENABLED_FOR_USERS"
            );

            migrationBuilder.RenameColumn(
                name: "CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                newName: "USER_ID"
            );

            migrationBuilder.RenameIndex(
                name: "IX_EXTERNAL_LOGINS_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                newName: "IX_EXTERNAL_LOGINS_USER_ID"
            );

            migrationBuilder.RenameColumn(
                name: "CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                newName: "USER_ID"
            );

            migrationBuilder.RenameIndex(
                name: "IX_DEVICE_REGISTRATIONS_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                newName: "IX_DEVICE_REGISTRATIONS_USER_ID"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_DEVICE_REGISTRATIONS_USERS_USER_ID",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                column: "USER_ID",
                principalSchema: "IDENTITY",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade
            );

            migrationBuilder.AddForeignKey(
                name: "FK_EXTERNAL_LOGINS_USERS_USER_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                column: "USER_ID",
                principalSchema: "IDENTITY",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade
            );

            migrationBuilder.AddForeignKey(
                name: "FK_OTP_CODES_USERS_USER_ID",
                schema: "IDENTITY",
                table: "OTP_CODES",
                column: "USER_ID",
                principalSchema: "IDENTITY",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade
            );

            migrationBuilder.AddForeignKey(
                name: "FK_REFRESH_TOKENS_USERS_USER_ID",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                column: "USER_ID",
                principalSchema: "IDENTITY",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade
            );
        }
    }
}
