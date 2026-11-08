using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddSovereignAccountWorld : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ActiveBranchName",
                schema: "identity",
                table: "Admins",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Bio",
                schema: "identity",
                table: "Admins",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClubAffiliation",
                schema: "identity",
                table: "Admins",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CoachingLicensesJson",
                schema: "identity",
                table: "Admins",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAvailableForOperations",
                schema: "identity",
                table: "Admins",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "StaffCode",
                schema: "identity",
                table: "Admins",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TacticalPhilosophyJson",
                schema: "identity",
                table: "Admins",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AdminCredentials",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Category = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IssuingBody = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CredentialTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CertificateNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IssuedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VerificationStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AttachmentUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    StadiumZonesJson = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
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
                    table.PrimaryKey("PK_AdminCredentials", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminCredentials_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AdminDelegations",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PrincipalAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DelegateAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DelegateDisplayName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DelegationType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    GrantedScopesJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Justification = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_AdminDelegations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminDelegations_Admins_PrincipalAdminId",
                        column: x => x.PrincipalAdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AdminDevices",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeviceName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DeviceCategory = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PlatformOs = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    HardwareFingerprint = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    PostureScore = table.Column<int>(type: "int", nullable: false),
                    IsTrusted = table.Column<bool>(type: "bit", nullable: false),
                    LastOfflineSyncAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    OfflinePackagesJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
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
                    table.PrimaryKey("PK_AdminDevices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminDevices_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AdminPreferences",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SchemaVersion = table.Column<int>(type: "int", nullable: false),
                    ThemeMode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AccentHue = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    InterfaceDensity = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PrivacyBlurEnabled = table.Column<bool>(type: "bit", nullable: false),
                    SunlightModeEnabled = table.Column<bool>(type: "bit", nullable: false),
                    ColorBlindMode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ReducedMotionEnabled = table.Column<bool>(type: "bit", nullable: false),
                    AriaVerbosity = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    TypographyScale = table.Column<int>(type: "int", nullable: false),
                    LanguageCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    OperatingTimezone = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    NumeralSystem = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CalendarSystem = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    FirstDayOfWeek = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    TelemetryUnitSystem = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    TacticalIdentityJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    AiCopilotPersonaJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    NotificationMatrixJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    LaunchpadHotkeysJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    SavedPresetsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    ExpenseLedgerJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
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
                    table.PrimaryKey("PK_AdminPreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminPreferences_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AdminSecurityProfiles",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DuressPinHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    TravelShieldEnabled = table.Column<bool>(type: "bit", nullable: false),
                    TravelShieldExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AllowedCidrsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    SigningKeyPublicPem = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    SigningPinHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    DigitalSealSvg = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    EncryptedVaultCiphertext = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    CalDavFeedTokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    SupportVerificationPin = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    SupportPinExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SuccessionCustodianAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AiTelemetryConsentEnabled = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_AdminSecurityProfiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminSecurityProfiles_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AdminSshKeys",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    KeyType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PublicKeyMaterial = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    FingerprintSha256 = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    LastUsedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_AdminSshKeys", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminSshKeys_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AdminWebhooks",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    TargetUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SecretHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    SubscribedEventsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    LastDeliveryAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastDeliveryStatusCode = table.Column<int>(type: "int", nullable: true),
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
                    table.PrimaryKey("PK_AdminWebhooks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminWebhooks_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PersonalAccessTokens",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    TokenPrefix = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ScopesJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastUsedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedReason = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    LastUsedIp = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_PersonalAccessTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PersonalAccessTokens_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdminCredentials_AdminId",
                schema: "identity",
                table: "AdminCredentials",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminCredentials_AdminId_Category",
                schema: "identity",
                table: "AdminCredentials",
                columns: new[] { "AdminId", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminCredentials_TenantId",
                schema: "identity",
                table: "AdminCredentials",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminDelegations_DelegateAdminId",
                schema: "identity",
                table: "AdminDelegations",
                column: "DelegateAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminDelegations_PrincipalAdminId",
                schema: "identity",
                table: "AdminDelegations",
                column: "PrincipalAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminDelegations_TenantId",
                schema: "identity",
                table: "AdminDelegations",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminDevices_AdminId",
                schema: "identity",
                table: "AdminDevices",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminDevices_TenantId",
                schema: "identity",
                table: "AdminDevices",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminPreferences_AdminId",
                schema: "identity",
                table: "AdminPreferences",
                column: "AdminId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdminPreferences_TenantId",
                schema: "identity",
                table: "AdminPreferences",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminSecurityProfiles_AdminId",
                schema: "identity",
                table: "AdminSecurityProfiles",
                column: "AdminId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdminSecurityProfiles_TenantId",
                schema: "identity",
                table: "AdminSecurityProfiles",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminSshKeys_AdminId",
                schema: "identity",
                table: "AdminSshKeys",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminSshKeys_TenantId",
                schema: "identity",
                table: "AdminSshKeys",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminWebhooks_AdminId",
                schema: "identity",
                table: "AdminWebhooks",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminWebhooks_TenantId",
                schema: "identity",
                table: "AdminWebhooks",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PersonalAccessTokens_AdminId",
                schema: "identity",
                table: "PersonalAccessTokens",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_PersonalAccessTokens_TenantId",
                schema: "identity",
                table: "PersonalAccessTokens",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PersonalAccessTokens_TokenHash",
                schema: "identity",
                table: "PersonalAccessTokens",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdminCredentials",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "AdminDelegations",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "AdminDevices",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "AdminPreferences",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "AdminSecurityProfiles",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "AdminSshKeys",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "AdminWebhooks",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "PersonalAccessTokens",
                schema: "identity");

            migrationBuilder.DropColumn(
                name: "ActiveBranchName",
                schema: "identity",
                table: "Admins");

            migrationBuilder.DropColumn(
                name: "Bio",
                schema: "identity",
                table: "Admins");

            migrationBuilder.DropColumn(
                name: "ClubAffiliation",
                schema: "identity",
                table: "Admins");

            migrationBuilder.DropColumn(
                name: "CoachingLicensesJson",
                schema: "identity",
                table: "Admins");

            migrationBuilder.DropColumn(
                name: "IsAvailableForOperations",
                schema: "identity",
                table: "Admins");

            migrationBuilder.DropColumn(
                name: "StaffCode",
                schema: "identity",
                table: "Admins");

            migrationBuilder.DropColumn(
                name: "TacticalPhilosophyJson",
                schema: "identity",
                table: "Admins");
        }
    }
}
