using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "customfields");

            migrationBuilder.CreateTable(
                name: "CustomFieldEncryptionAuditLogs",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantCode = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    FieldDefinitionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    PlatformKeyId = table.Column<int>(type: "int", nullable: false),
                    TenantKeyVersion = table.Column<int>(type: "int", nullable: false),
                    ActorId = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    IpAddress = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    UserAgent = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_CustomFieldEncryptionAuditLogs", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "CustomFieldMigrationSessions",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantCode = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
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
                    ErrorMessage = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_CustomFieldMigrationSessions", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "CustomFields",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsGloballyAvailable = table.Column<bool>(
                        type: "bit",
                        nullable: false,
                        defaultValue: false
                    ),
                    EntityTypeKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Key = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    LabelEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    LabelAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    PlaceholderEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    PlaceholderAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    ValueType = table.Column<int>(type: "int", nullable: false),
                    IsRequired = table.Column<bool>(type: "bit", nullable: false),
                    Options = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    OptionsAr = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    ReferenceTargetEntityTypeKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ValidatorKind = table.Column<int>(type: "int", nullable: true),
                    ValidatorParam = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Sensitivity = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsExportable = table.Column<bool>(
                        type: "bit",
                        nullable: false,
                        defaultValue: true
                    ),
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
                    table.PrimaryKey("PK_CustomFields", x => x.Id);
                    table.CheckConstraint(
                        "CK_CustomFields_TenantScope",
                        "[TenantId] IS NULL OR [IsGloballyAvailable] = 0"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CustomFieldTenantEncryptionKeys",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantCode = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    ActiveVersion = table.Column<int>(type: "int", nullable: false),
                    EncryptedTenantSecret = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ProviderType = table.Column<int>(type: "int", nullable: false),
                    ExternalKeyArn = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    LastRotatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastRotatedBy = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_CustomFieldTenantEncryptionKeys", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "ExtensibleEntityTypes",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    OwningModule = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    DisplayNameEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DisplayNameAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    PermissionResource = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    HasFrontendScreen = table.Column<bool>(type: "bit", nullable: false),
                    ConcurrencyStamp = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_ExtensibleEntityTypes", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "FieldGroups",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EntityTypeKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    StableKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    LabelEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    LabelAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    ConcurrencyStamp = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_FieldGroups", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "FieldValueSnapshots",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    JobRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntityFieldValueId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    FieldDefinitionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    PriorStateJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CapturedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FieldValueSnapshots", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "InboxMessages",
                schema: "customfields",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HandlerName = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    ProcessedOn = table.Column<DateTime>(type: "datetime2", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxMessages", x => new { x.EventId, x.HandlerName });
                }
            );

            migrationBuilder.CreateTable(
                name: "OptionSets",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StableKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    LabelEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    LabelAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IsSystemManaged = table.Column<bool>(type: "bit", nullable: false),
                    ConcurrencyStamp = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_OptionSets", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OccurredOn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ProcessedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RetryCount = table.Column<int>(type: "int", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(max)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessages", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "CustomFieldValues",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CustomFieldId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntityTypeKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    OwnerEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ValueText = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    ValueNumber = table.Column<decimal>(
                        type: "decimal(18,6)",
                        precision: 18,
                        scale: 6,
                        nullable: true
                    ),
                    ValueBoolean = table.Column<bool>(type: "bit", nullable: true),
                    ValueDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ValueDateOnly = table.Column<DateOnly>(type: "date", nullable: true),
                    ValueTimeZoneId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ValueLongText = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ValueCurrencyCode = table.Column<string>(
                        type: "nvarchar(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    ValueTargetEntityTypeKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ValueTargetEntityId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_CustomFieldValues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomFieldValues_CustomFields_CustomFieldId",
                        column: x => x.CustomFieldId,
                        principalSchema: "customfields",
                        principalTable: "CustomFields",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "FieldDefinitions",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EntityTypeKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    StableKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    LabelEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    LabelAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    IsRequired = table.Column<bool>(type: "bit", nullable: false),
                    IsSearchable = table.Column<bool>(type: "bit", nullable: false),
                    IsExportable = table.Column<bool>(type: "bit", nullable: false),
                    Sensitivity = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    FieldGroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CurrentVersionNumber = table.Column<int>(type: "int", nullable: false),
                    ConcurrencyStamp = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    CorrelationId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_FieldDefinitions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FieldDefinitions_FieldGroups_FieldGroupId",
                        column: x => x.FieldGroupId,
                        principalSchema: "customfields",
                        principalTable: "FieldGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OptionSetVersions",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OptionSetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConcurrencyStamp = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_OptionSetVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OptionSetVersions_OptionSets_OptionSetId",
                        column: x => x.OptionSetId,
                        principalSchema: "customfields",
                        principalTable: "OptionSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "FieldVersions",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FieldDefinitionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    OptionSetVersionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    ValueType = table.Column<int>(type: "int", nullable: false),
                    ConfigJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PlaceholderEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    PlaceholderAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    EffectiveFromUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EffectiveToUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConcurrencyStamp = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    CorrelationId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_FieldVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FieldVersions_FieldDefinitions_FieldDefinitionId",
                        column: x => x.FieldDefinitionId,
                        principalSchema: "customfields",
                        principalTable: "FieldDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_FieldVersions_OptionSetVersions_OptionSetVersionId",
                        column: x => x.OptionSetVersionId,
                        principalSchema: "customfields",
                        principalTable: "OptionSetVersions",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OptionSetItems",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OptionSetVersionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    Key = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    LabelEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    LabelAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    Color = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    IconKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ConcurrencyStamp = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_OptionSetItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OptionSetItems_OptionSetVersions_OptionSetVersionId",
                        column: x => x.OptionSetVersionId,
                        principalSchema: "customfields",
                        principalTable: "OptionSetVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "FieldVisibilityRules",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FieldVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleType = table.Column<int>(type: "int", nullable: false),
                    ExpressionJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    ConcurrencyStamp = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_FieldVisibilityRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FieldVisibilityRules_FieldVersions_FieldVersionId",
                        column: x => x.FieldVersionId,
                        principalSchema: "customfields",
                        principalTable: "FieldVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "FieldOptions",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FieldVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    OptionSetItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LabelEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    LabelAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    Color = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    IconKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ConcurrencyStamp = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_FieldOptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FieldOptions_FieldVersions_FieldVersionId",
                        column: x => x.FieldVersionId,
                        principalSchema: "customfields",
                        principalTable: "FieldVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_FieldOptions_OptionSetItems_OptionSetItemId",
                        column: x => x.OptionSetItemId,
                        principalSchema: "customfields",
                        principalTable: "OptionSetItems",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "EntityFieldValues",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EntityTypeKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    OwnerEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FieldDefinitionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    FieldVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ValueText = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    ValueNumber = table.Column<decimal>(
                        type: "decimal(18,6)",
                        precision: 18,
                        scale: 6,
                        nullable: true
                    ),
                    ValueBoolean = table.Column<bool>(type: "bit", nullable: true),
                    ValueDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ValueDateOnly = table.Column<DateOnly>(type: "date", nullable: true),
                    ValueTimeZoneId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ValueLongText = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ValueCurrencyCode = table.Column<string>(
                        type: "nvarchar(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    ValueTargetEntityTypeKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ValueTargetEntityId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    ValueOptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConcurrencyStamp = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_EntityFieldValues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EntityFieldValues_FieldDefinitions_FieldDefinitionId",
                        column: x => x.FieldDefinitionId,
                        principalSchema: "customfields",
                        principalTable: "FieldDefinitions",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_EntityFieldValues_FieldOptions_ValueOptionId",
                        column: x => x.ValueOptionId,
                        principalSchema: "customfields",
                        principalTable: "FieldOptions",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_EntityFieldValues_FieldVersions_FieldVersionId",
                        column: x => x.FieldVersionId,
                        principalSchema: "customfields",
                        principalTable: "FieldVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "EntityFieldValueOptions",
                schema: "customfields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EntityFieldValueId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    FieldOptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    OptionLabelSnapshot = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_EntityFieldValueOptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EntityFieldValueOptions_EntityFieldValueId",
                        column: x => x.EntityFieldValueId,
                        principalSchema: "customfields",
                        principalTable: "EntityFieldValues",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_EntityFieldValueOptions_FieldOptionId",
                        column: x => x.FieldOptionId,
                        principalSchema: "customfields",
                        principalTable: "FieldOptions",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldEncryptionAuditLogs_ActorId_Timestamp",
                schema: "customfields",
                table: "CustomFieldEncryptionAuditLogs",
                columns: new[] { "ActorId", "Timestamp" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldEncryptionAuditLogs_TenantId",
                schema: "customfields",
                table: "CustomFieldEncryptionAuditLogs",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldEncryptionAuditLogs_TenantId_FieldDefinitionId_Timestamp",
                schema: "customfields",
                table: "CustomFieldEncryptionAuditLogs",
                columns: new[] { "TenantId", "FieldDefinitionId", "Timestamp" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldMigrationSessions_StartedAt",
                schema: "customfields",
                table: "CustomFieldMigrationSessions",
                column: "StartedAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldMigrationSessions_TenantId",
                schema: "customfields",
                table: "CustomFieldMigrationSessions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldMigrationSessions_TenantId_Status",
                schema: "customfields",
                table: "CustomFieldMigrationSessions",
                columns: new[] { "TenantId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFields_TenantId",
                schema: "customfields",
                table: "CustomFields",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFields_TenantId_EntityTypeKey_Key",
                schema: "customfields",
                table: "CustomFields",
                columns: new[] { "TenantId", "EntityTypeKey", "Key" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldTenantEncryptionKeys_TenantCode",
                schema: "customfields",
                table: "CustomFieldTenantEncryptionKeys",
                column: "TenantCode"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldTenantEncryptionKeys_TenantId",
                schema: "customfields",
                table: "CustomFieldTenantEncryptionKeys",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldTenantEncryptionKeys_TenantId_Status",
                schema: "customfields",
                table: "CustomFieldTenantEncryptionKeys",
                columns: new[] { "TenantId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldValues_CustomFieldId",
                schema: "customfields",
                table: "CustomFieldValues",
                column: "CustomFieldId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldValues_TenantId",
                schema: "customfields",
                table: "CustomFieldValues",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldValues_TenantId_EntityTypeKey_OwnerEntityId_CustomFieldId",
                schema: "customfields",
                table: "CustomFieldValues",
                columns: new[] { "TenantId", "EntityTypeKey", "OwnerEntityId", "CustomFieldId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldValues_ValueTargetEntityTypeKey_ValueTargetEntityId",
                schema: "customfields",
                table: "CustomFieldValues",
                columns: new[] { "ValueTargetEntityTypeKey", "ValueTargetEntityId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_EntityFieldValueId_FieldOptionId",
                schema: "customfields",
                table: "EntityFieldValueOptions",
                columns: new[] { "EntityFieldValueId", "FieldOptionId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_FieldOptionId",
                schema: "customfields",
                table: "EntityFieldValueOptions",
                column: "FieldOptionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_TenantId",
                schema: "customfields",
                table: "EntityFieldValueOptions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValues_FieldDefinitionId",
                schema: "customfields",
                table: "EntityFieldValues",
                column: "FieldDefinitionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValues_FieldVersionId",
                schema: "customfields",
                table: "EntityFieldValues",
                column: "FieldVersionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValues_TenantId",
                schema: "customfields",
                table: "EntityFieldValues",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValues_TenantId_EntityTypeKey_OwnerEntityId_FieldDefinitionId",
                schema: "customfields",
                table: "EntityFieldValues",
                columns: new[]
                {
                    "TenantId",
                    "EntityTypeKey",
                    "OwnerEntityId",
                    "FieldDefinitionId",
                },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValues_ValueOptionId",
                schema: "customfields",
                table: "EntityFieldValues",
                column: "ValueOptionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValues_ValueTargetEntityTypeKey_ValueTargetEntityId",
                schema: "customfields",
                table: "EntityFieldValues",
                columns: new[] { "ValueTargetEntityTypeKey", "ValueTargetEntityId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ExtensibleEntityTypes_Key",
                schema: "customfields",
                table: "ExtensibleEntityTypes",
                column: "Key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldDefinitions_FieldGroupId",
                schema: "customfields",
                table: "FieldDefinitions",
                column: "FieldGroupId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldDefinitions_TenantId",
                schema: "customfields",
                table: "FieldDefinitions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldDefinitions_TenantId_EntityTypeKey_StableKey",
                schema: "customfields",
                table: "FieldDefinitions",
                columns: new[] { "TenantId", "EntityTypeKey", "StableKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldGroups_TenantId",
                schema: "customfields",
                table: "FieldGroups",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldGroups_TenantId_EntityTypeKey_StableKey",
                schema: "customfields",
                table: "FieldGroups",
                columns: new[] { "TenantId", "EntityTypeKey", "StableKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldOptions_FieldVersionId_Key",
                schema: "customfields",
                table: "FieldOptions",
                columns: new[] { "FieldVersionId", "Key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldOptions_FieldVersionId_OptionSetItemId",
                schema: "customfields",
                table: "FieldOptions",
                columns: new[] { "FieldVersionId", "OptionSetItemId" },
                unique: true,
                filter: "[OptionSetItemId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldOptions_OptionSetItemId",
                schema: "customfields",
                table: "FieldOptions",
                column: "OptionSetItemId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldOptions_TenantId",
                schema: "customfields",
                table: "FieldOptions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldValueSnapshots_ExpiresAtUtc",
                schema: "customfields",
                table: "FieldValueSnapshots",
                column: "ExpiresAtUtc"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldValueSnapshots_JobRunId",
                schema: "customfields",
                table: "FieldValueSnapshots",
                column: "JobRunId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldValueSnapshots_TenantId",
                schema: "customfields",
                table: "FieldValueSnapshots",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldVersions_FieldDefinitionId_Status",
                schema: "customfields",
                table: "FieldVersions",
                columns: new[] { "FieldDefinitionId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldVersions_FieldDefinitionId_VersionNumber",
                schema: "customfields",
                table: "FieldVersions",
                columns: new[] { "FieldDefinitionId", "VersionNumber" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldVersions_OptionSetVersionId",
                schema: "customfields",
                table: "FieldVersions",
                column: "OptionSetVersionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldVersions_TenantId",
                schema: "customfields",
                table: "FieldVersions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldVisibilityRules_FieldVersionId_Priority",
                schema: "customfields",
                table: "FieldVisibilityRules",
                columns: new[] { "FieldVersionId", "Priority" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_FieldVisibilityRules_TenantId",
                schema: "customfields",
                table: "FieldVisibilityRules",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_customfields_InboxMessages_ProcessedOn",
                schema: "customfields",
                table: "InboxMessages",
                column: "ProcessedOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OptionSetItems_OptionSetVersionId_Key",
                schema: "customfields",
                table: "OptionSetItems",
                columns: new[] { "OptionSetVersionId", "Key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OptionSetItems_TenantId",
                schema: "customfields",
                table: "OptionSetItems",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OptionSets_TenantId",
                schema: "customfields",
                table: "OptionSets",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OptionSets_TenantId_StableKey",
                schema: "customfields",
                table: "OptionSets",
                columns: new[] { "TenantId", "StableKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OptionSetVersions_OptionSetId_Status",
                schema: "customfields",
                table: "OptionSetVersions",
                columns: new[] { "OptionSetId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OptionSetVersions_OptionSetId_VersionNumber",
                schema: "customfields",
                table: "OptionSetVersions",
                columns: new[] { "OptionSetId", "VersionNumber" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OptionSetVersions_TenantId",
                schema: "customfields",
                table: "OptionSetVersions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_customfields_OutboxMessages_ProcessedOn",
                schema: "customfields",
                table: "OutboxMessages",
                column: "ProcessedOn"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomFieldEncryptionAuditLogs",
                schema: "customfields"
            );

            migrationBuilder.DropTable(
                name: "CustomFieldMigrationSessions",
                schema: "customfields"
            );

            migrationBuilder.DropTable(
                name: "CustomFieldTenantEncryptionKeys",
                schema: "customfields"
            );

            migrationBuilder.DropTable(name: "CustomFieldValues", schema: "customfields");

            migrationBuilder.DropTable(name: "EntityFieldValueOptions", schema: "customfields");

            migrationBuilder.DropTable(name: "ExtensibleEntityTypes", schema: "customfields");

            migrationBuilder.DropTable(name: "FieldValueSnapshots", schema: "customfields");

            migrationBuilder.DropTable(name: "FieldVisibilityRules", schema: "customfields");

            migrationBuilder.DropTable(name: "InboxMessages", schema: "customfields");

            migrationBuilder.DropTable(name: "OutboxMessages", schema: "customfields");

            migrationBuilder.DropTable(name: "CustomFields", schema: "customfields");

            migrationBuilder.DropTable(name: "EntityFieldValues", schema: "customfields");

            migrationBuilder.DropTable(name: "FieldOptions", schema: "customfields");

            migrationBuilder.DropTable(name: "FieldVersions", schema: "customfields");

            migrationBuilder.DropTable(name: "OptionSetItems", schema: "customfields");

            migrationBuilder.DropTable(name: "FieldDefinitions", schema: "customfields");

            migrationBuilder.DropTable(name: "OptionSetVersions", schema: "customfields");

            migrationBuilder.DropTable(name: "FieldGroups", schema: "customfields");

            migrationBuilder.DropTable(name: "OptionSets", schema: "customfields");
        }
    }
}
