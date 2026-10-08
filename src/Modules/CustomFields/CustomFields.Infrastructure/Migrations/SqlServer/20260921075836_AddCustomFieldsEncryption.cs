using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddCustomFieldsEncryption type.
    /// </summary>
    public partial class AddCustomFieldsEncryption : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CustomFieldEncryptionAuditLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FieldDefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PlatformKeyId = table.Column<int>(type: "int", nullable: false),
                    TenantKeyVersion = table.Column<int>(type: "int", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IpAddress = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomFieldEncryptionAuditLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CustomFieldMigrationSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FromPlatformKeyId = table.Column<int>(type: "int", nullable: false),
                    ToPlatformKeyId = table.Column<int>(type: "int", nullable: false),
                    FromTenantVersion = table.Column<int>(type: "int", nullable: false),
                    ToTenantVersion = table.Column<int>(type: "int", nullable: false),
                    TotalRecords = table.Column<int>(type: "int", nullable: false),
                    ProcessedRecords = table.Column<int>(type: "int", nullable: false),
                    FailedRecords = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomFieldMigrationSessions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CustomFieldTenantEncryptionKeys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ActiveVersion = table.Column<int>(type: "int", nullable: false),
                    EncryptedTenantSecret = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ProviderType = table.Column<int>(type: "int", nullable: false),
                    ExternalKeyArn = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LastRotatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastRotatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomFieldTenantEncryptionKeys", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldEncryptionAuditLogs_ActorId_Timestamp",
                table: "CustomFieldEncryptionAuditLogs",
                columns: new[] { "ActorId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldEncryptionAuditLogs_TenantId",
                table: "CustomFieldEncryptionAuditLogs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldEncryptionAuditLogs_TenantId_FieldDefinitionId_Timestamp",
                table: "CustomFieldEncryptionAuditLogs",
                columns: new[] { "TenantId", "FieldDefinitionId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldMigrationSessions_StartedAt",
                table: "CustomFieldMigrationSessions",
                column: "StartedAt");

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldMigrationSessions_TenantId",
                table: "CustomFieldMigrationSessions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldMigrationSessions_TenantId_Status",
                table: "CustomFieldMigrationSessions",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldTenantEncryptionKeys_TenantCode",
                table: "CustomFieldTenantEncryptionKeys",
                column: "TenantCode");

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldTenantEncryptionKeys_TenantId",
                table: "CustomFieldTenantEncryptionKeys",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldTenantEncryptionKeys_TenantId_Status",
                table: "CustomFieldTenantEncryptionKeys",
                columns: new[] { "TenantId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomFieldEncryptionAuditLogs");

            migrationBuilder.DropTable(
                name: "CustomFieldMigrationSessions");

            migrationBuilder.DropTable(
                name: "CustomFieldTenantEncryptionKeys");
        }
    }
}
