using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddUnifiedAuthSecurityPoliciesAndResetGrants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AccountSetupTokenFailedAttempts",
                schema: "identity",
                table: "Users",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "PasswordLastChanged",
                schema: "identity",
                table: "Users",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "CheckBreachedPasswords",
                schema: "identity",
                table: "TenantSettings",
                type: "bit",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<int>(
                name: "PasswordHistoryCount",
                schema: "identity",
                table: "TenantSettings",
                type: "int",
                nullable: false,
                defaultValue: 5
            );

            migrationBuilder.AddColumn<bool>(
                name: "PasswordRequireLowercase",
                schema: "identity",
                table: "TenantSettings",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "AbsoluteExpiresAt",
                schema: "identity",
                table: "RefreshTokens",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "AccountSetupTokenFailedAttempts",
                schema: "identity",
                table: "Admins",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.CreateTable(
                name: "PasswordHistories",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PrincipalType = table.Column<int>(type: "int", nullable: false),
                    PrincipalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PasswordHash = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    RecordedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_PasswordHistories", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "PasswordResetTokens",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NormalizedEmail = table.Column<string>(
                        type: "nvarchar(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    TokenHash = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    Purpose = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    ScopedTenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AllowedTenantIdsJson = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    SourceCredentialId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FailedAttempts = table.Column<int>(
                        type: "int",
                        nullable: false,
                        defaultValue: 0
                    ),
                    IsConsumed = table.Column<bool>(
                        type: "bit",
                        nullable: false,
                        defaultValue: false
                    ),
                    ConsumedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_PasswordResetTokens", x => x.Id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdHist_Principal_RecAt",
                schema: "identity",
                table: "PasswordHistories",
                columns: new[] { "PrincipalType", "PrincipalId", "RecordedAtUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_Email_State",
                schema: "identity",
                table: "PasswordResetTokens",
                columns: new[] { "NormalizedEmail", "Purpose", "IsConsumed", "ExpiresAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_Expires",
                schema: "identity",
                table: "PasswordResetTokens",
                column: "ExpiresAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_Hash",
                schema: "identity",
                table: "PasswordResetTokens",
                column: "TokenHash",
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PasswordHistories", schema: "identity");

            migrationBuilder.DropTable(name: "PasswordResetTokens", schema: "identity");

            migrationBuilder.DropColumn(
                name: "AccountSetupTokenFailedAttempts",
                schema: "identity",
                table: "Users"
            );

            migrationBuilder.DropColumn(
                name: "PasswordLastChanged",
                schema: "identity",
                table: "Users"
            );

            migrationBuilder.DropColumn(
                name: "CheckBreachedPasswords",
                schema: "identity",
                table: "TenantSettings"
            );

            migrationBuilder.DropColumn(
                name: "PasswordHistoryCount",
                schema: "identity",
                table: "TenantSettings"
            );

            migrationBuilder.DropColumn(
                name: "PasswordRequireLowercase",
                schema: "identity",
                table: "TenantSettings"
            );

            migrationBuilder.DropColumn(
                name: "AbsoluteExpiresAt",
                schema: "identity",
                table: "RefreshTokens"
            );

            migrationBuilder.DropColumn(
                name: "AccountSetupTokenFailedAttempts",
                schema: "identity",
                table: "Admins"
            );
        }
    }
}
