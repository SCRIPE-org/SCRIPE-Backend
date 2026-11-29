using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plugins.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "plugins");

            migrationBuilder.CreateTable(
                name: "InboxMessages",
                schema: "plugins",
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
                name: "OutboxMessages",
                schema: "plugins",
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
                name: "PluginDefinitions",
                schema: "plugins",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    NameAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    DescriptionAr = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    Tier = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Scope = table.Column<int>(type: "int", nullable: false),
                    DeveloperTenantId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    ManifestJson = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    IconUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ScreenshotsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ColorHue = table.Column<int>(type: "int", nullable: true),
                    ColorChroma = table.Column<double>(type: "float", nullable: true),
                    WorkspaceKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    AssemblyName = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    EntryPointType = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    BaseUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    FrontendUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    WebhookUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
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
                    table.PrimaryKey("PK_PluginDefinitions", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "PluginVersions",
                schema: "plugins",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PluginDefinitionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    Version = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    ReleaseNotes = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    ReleaseNotesAr = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    ManifestJson = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    IsLatest = table.Column<bool>(type: "bit", nullable: false),
                    ReleasedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_PluginVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PluginVersions_PluginDefinitions_PluginDefinitionId",
                        column: x => x.PluginDefinitionId,
                        principalSchema: "plugins",
                        principalTable: "PluginDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PluginInstallations",
                schema: "plugins",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PluginDefinitionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PluginVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    SettingsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InstalledAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    InstalledByUserId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    LastHealthCheckAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    HealthCheckPassing = table.Column<bool>(type: "bit", nullable: false),
                    ConsecutiveHealthCheckFails = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_PluginInstallations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PluginInstallations_PluginDefinitions_PluginDefinitionId",
                        column: x => x.PluginDefinitionId,
                        principalSchema: "plugins",
                        principalTable: "PluginDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_PluginInstallations_PluginVersions_PluginVersionId",
                        column: x => x.PluginVersionId,
                        principalSchema: "plugins",
                        principalTable: "PluginVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PluginApiKeys",
                schema: "plugins",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PluginInstallationId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KeyHash = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    KeyPrefix = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastUsedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_PluginApiKeys", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PluginApiKeys_PluginInstallations_PluginInstallationId",
                        column: x => x.PluginInstallationId,
                        principalSchema: "plugins",
                        principalTable: "PluginInstallations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PluginDataStores",
                schema: "plugins",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PluginInstallationId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Namespace = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Key = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    ValueJson = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    ValueSizeBytes = table.Column<long>(type: "bigint", nullable: false),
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
                    table.PrimaryKey("PK_PluginDataStores", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PluginDataStores_PluginInstallations_PluginInstallationId",
                        column: x => x.PluginInstallationId,
                        principalSchema: "plugins",
                        principalTable: "PluginInstallations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PluginExecutionLogs",
                schema: "plugins",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PluginInstallationId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Endpoint = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    HttpMethod = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    HttpStatusCode = table.Column<int>(type: "int", nullable: true),
                    DurationMs = table.Column<int>(type: "int", nullable: false),
                    IsSuccess = table.Column<bool>(type: "bit", nullable: false),
                    ErrorMessage = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    ExecutedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_PluginExecutionLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PluginExecutionLogs_PluginInstallations_PluginInstallationId",
                        column: x => x.PluginInstallationId,
                        principalSchema: "plugins",
                        principalTable: "PluginInstallations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PluginPermissionGrants",
                schema: "plugins",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PluginInstallationId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Permission = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    GrantedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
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
                    table.PrimaryKey("PK_PluginPermissionGrants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PluginPermissionGrants_PluginInstallations_PluginInstallationId",
                        column: x => x.PluginInstallationId,
                        principalSchema: "plugins",
                        principalTable: "PluginInstallations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PluginWebhookSubscriptions",
                schema: "plugins",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PluginInstallationId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventType = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    CallbackUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_PluginWebhookSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PluginWebhookSubscriptions_PluginInstallations_PluginInstallationId",
                        column: x => x.PluginInstallationId,
                        principalSchema: "plugins",
                        principalTable: "PluginInstallations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugins_InboxMessages_ProcessedOn",
                schema: "plugins",
                table: "InboxMessages",
                column: "ProcessedOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugins_OutboxMessages_ProcessedOn",
                schema: "plugins",
                table: "OutboxMessages",
                column: "ProcessedOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginApiKeys_KeyHash",
                schema: "plugins",
                table: "PluginApiKeys",
                column: "KeyHash",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginApiKeys_PluginInstallationId_TenantId",
                schema: "plugins",
                table: "PluginApiKeys",
                columns: new[] { "PluginInstallationId", "TenantId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginDataStores_PluginInstallationId_Namespace_Key",
                schema: "plugins",
                table: "PluginDataStores",
                columns: new[] { "PluginInstallationId", "Namespace", "Key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginDataStores_TenantId_PluginInstallationId",
                schema: "plugins",
                table: "PluginDataStores",
                columns: new[] { "TenantId", "PluginInstallationId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginDefinitions_DeveloperTenantId",
                schema: "plugins",
                table: "PluginDefinitions",
                column: "DeveloperTenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginDefinitions_Key",
                schema: "plugins",
                table: "PluginDefinitions",
                column: "Key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginDefinitions_Status",
                schema: "plugins",
                table: "PluginDefinitions",
                column: "Status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginDefinitions_Tier",
                schema: "plugins",
                table: "PluginDefinitions",
                column: "Tier"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginExecutionLogs_PluginInstallationId_ExecutedAt",
                schema: "plugins",
                table: "PluginExecutionLogs",
                columns: new[] { "PluginInstallationId", "ExecutedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginExecutionLogs_TenantId",
                schema: "plugins",
                table: "PluginExecutionLogs",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_PluginDefinitionId",
                schema: "plugins",
                table: "PluginInstallations",
                column: "PluginDefinitionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_PluginVersionId",
                schema: "plugins",
                table: "PluginInstallations",
                column: "PluginVersionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_Status",
                schema: "plugins",
                table: "PluginInstallations",
                column: "Status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_TenantId",
                schema: "plugins",
                table: "PluginInstallations",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_TenantId_PluginDefinitionId",
                schema: "plugins",
                table: "PluginInstallations",
                columns: new[] { "TenantId", "PluginDefinitionId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginPermissionGrants_PluginInstallationId_Permission",
                schema: "plugins",
                table: "PluginPermissionGrants",
                columns: new[] { "PluginInstallationId", "Permission" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginPermissionGrants_TenantId",
                schema: "plugins",
                table: "PluginPermissionGrants",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginVersions_PluginDefinitionId_IsLatest",
                schema: "plugins",
                table: "PluginVersions",
                columns: new[] { "PluginDefinitionId", "IsLatest" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginVersions_PluginDefinitionId_Version",
                schema: "plugins",
                table: "PluginVersions",
                columns: new[] { "PluginDefinitionId", "Version" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginWebhookSubscriptions_PluginInstallationId_EventType",
                schema: "plugins",
                table: "PluginWebhookSubscriptions",
                columns: new[] { "PluginInstallationId", "EventType" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PluginWebhookSubscriptions_TenantId",
                schema: "plugins",
                table: "PluginWebhookSubscriptions",
                column: "TenantId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "InboxMessages", schema: "plugins");

            migrationBuilder.DropTable(name: "OutboxMessages", schema: "plugins");

            migrationBuilder.DropTable(name: "PluginApiKeys", schema: "plugins");

            migrationBuilder.DropTable(name: "PluginDataStores", schema: "plugins");

            migrationBuilder.DropTable(name: "PluginExecutionLogs", schema: "plugins");

            migrationBuilder.DropTable(name: "PluginPermissionGrants", schema: "plugins");

            migrationBuilder.DropTable(name: "PluginWebhookSubscriptions", schema: "plugins");

            migrationBuilder.DropTable(name: "PluginInstallations", schema: "plugins");

            migrationBuilder.DropTable(name: "PluginVersions", schema: "plugins");

            migrationBuilder.DropTable(name: "PluginDefinitions", schema: "plugins");
        }
    }
}
