using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "identity");

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    HttpMethod = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: true
                    ),
                    Endpoint = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    EntityType = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    EntityId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    OldValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NewValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ChangedProperties = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Username = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    IsAdmin = table.Column<bool>(type: "bit", nullable: false),
                    IpAddress = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    UserAgent = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CorrelationId = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    StatusCode = table.Column<int>(type: "int", nullable: true),
                    DurationMs = table.Column<long>(type: "bigint", nullable: true),
                    IsSuccess = table.Column<bool>(type: "bit", nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Metadata = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModuleTag = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "InboxMessages",
                schema: "identity",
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
                name: "LoginThemes",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Slug = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    LongDescription = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    AuthorName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    Version = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    Category = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    TargetIndustry = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    TagsJson = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    PreviewImageUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    PreviewDarkImageUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ThumbnailImageUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ScreenshotsJson = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    AccentColor = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    ThemeDataJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    ThemeSchemaVersion = table.Column<int>(type: "int", nullable: false),
                    IsFree = table.Column<bool>(type: "bit", nullable: false),
                    PricingType = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    MinTierLevel = table.Column<int>(type: "int", nullable: false),
                    IsAlsoBuyable = table.Column<bool>(type: "bit", nullable: false),
                    Price = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: true
                    ),
                    PriceCurrency = table.Column<string>(
                        type: "nvarchar(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsFeatured = table.Column<bool>(type: "bit", nullable: false),
                    FeaturedUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsNew = table.Column<bool>(type: "bit", nullable: false),
                    LikeCount = table.Column<int>(type: "int", nullable: false),
                    UsageCount = table.Column<int>(type: "int", nullable: false),
                    CompatibleLayouts = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    HasDarkMode = table.Column<bool>(type: "bit", nullable: false),
                    HasAccessibilityPreset = table.Column<bool>(type: "bit", nullable: false),
                    HasContentBlocks = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeprecatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeprecationNotice = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ReplacedBySlug = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_LoginThemes", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "NotificationPreferences",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Channel = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    Category = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    QuietHoursStart = table.Column<TimeSpan>(type: "time", nullable: true),
                    QuietHoursEnd = table.Column<TimeSpan>(type: "time", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationPreferences", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "OpenIddictApplications",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ApplicationType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ClientId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ClientSecret = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ClientType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ConcurrencyToken = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ConsentType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    DisplayName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DisplayNames = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    JsonWebKeySet = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Permissions = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PostLogoutRedirectUris = table.Column<string>(
                        type: "nvarchar(max)",
                        nullable: true
                    ),
                    Properties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RedirectUris = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Requirements = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Settings = table.Column<string>(type: "nvarchar(max)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictApplications", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "OpenIddictScopes",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ConcurrencyToken = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Descriptions = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DisplayName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DisplayNames = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    Properties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Resources = table.Column<string>(type: "nvarchar(max)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictScopes", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                schema: "identity",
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
                name: "Permissions",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Resource = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Action = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DefaultScope = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DescriptionEn = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DescriptionAr = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    NameEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    NameAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    Category = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    RequiredModule = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    RequiredFeature = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    PlatformOnly = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_Permissions", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "SignupSessions",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Ref = table.Column<string>(
                        type: "nvarchar(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Email = table.Column<string>(
                        type: "nvarchar(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    EditionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BillingCycle = table.Column<int>(type: "int", nullable: false),
                    Currency = table.Column<int>(type: "int", nullable: false),
                    DefaultLocale = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ActiveCheckoutSessionId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    UsedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignupSessions", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "SystemSettings",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefaultThemeJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    LayoutCatalogJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    SlotRegistryJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    LoginBrandingJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    SlotConfigJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 10000,
                        nullable: true
                    ),
                    DraftBrandingJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    DefaultCompanyName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    DefaultLogoUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DefaultFaviconUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DefaultLoginHeadline = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    DefaultLoginSubtitle = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DefaultPrimaryColor = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    DefaultSecondaryColor = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    DefaultTermsOfServiceUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DefaultPrivacyPolicyUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DashboardThemeJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    DraftDashboardThemeJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    SettingsVersion = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_SystemSettings", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "Tenants",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Code = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    ParentTenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    HierarchyLevel = table.Column<int>(type: "int", nullable: false),
                    HierarchyPath = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    Address = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CountryCode = table.Column<string>(
                        type: "nvarchar(2)",
                        maxLength: 2,
                        nullable: true
                    ),
                    TimeZone = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    EditionName = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    EditionEndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsSuspended = table.Column<bool>(type: "bit", nullable: false),
                    SuspensionType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    SuspensionReason = table.Column<string>(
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
                    table.PrimaryKey("PK_Tenants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tenants_Tenants_ParentTenantId",
                        column: x => x.ParentTenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "UserNotifications",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Title = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Body = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    Type = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    Category = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    ReadAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ActionUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserNotifications", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "Workspaces",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    NameEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    NameAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Icon = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsEnabled = table.Column<bool>(
                        type: "bit",
                        nullable: false,
                        defaultValue: true
                    ),
                    ColorHue = table.Column<int>(type: "int", nullable: true),
                    ColorChroma = table.Column<double>(type: "float", nullable: true),
                    Type = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false,
                        defaultValue: "Admin"
                    ),
                    ContextScope = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false,
                        defaultValue: "Both"
                    ),
                    FeatureFlag = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    HomeRoute = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    PlatformHomeRoute = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    RequiredPermission = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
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
                    table.PrimaryKey("PK_Workspaces", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "LoginThemePurchases",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoginThemeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurchasedByAdminId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    PaidAmount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    Currency = table.Column<string>(
                        type: "nvarchar(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    TransactionRef = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    PurchasedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsRefunded = table.Column<bool>(type: "bit", nullable: false),
                    RefundedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_LoginThemePurchases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LoginThemePurchases_LoginThemes_LoginThemeId",
                        column: x => x.LoginThemeId,
                        principalSchema: "identity",
                        principalTable: "LoginThemes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OpenIddictAuthorizations",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ApplicationId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    ConcurrencyToken = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    CreationDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Properties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Scopes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    Subject = table.Column<string>(
                        type: "nvarchar(400)",
                        maxLength: 400,
                        nullable: true
                    ),
                    Type = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictAuthorizations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpenIddictAuthorizations_OpenIddictApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "identity",
                        principalTable: "OpenIddictApplications",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Admins",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FirstName = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    LastName = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    PhoneNumber = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    Email = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Username = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    PasswordHash = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsSuperAdmin = table.Column<bool>(type: "bit", nullable: false),
                    IsProtected = table.Column<bool>(type: "bit", nullable: false),
                    IsLastSuperAdminInTenant = table.Column<bool>(type: "bit", nullable: false),
                    DeactivationReason = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    IsAccountActivated = table.Column<bool>(
                        type: "bit",
                        nullable: false,
                        defaultValue: false
                    ),
                    MustChangePassword = table.Column<bool>(type: "bit", nullable: false),
                    AccountSetupTokenHash = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    AccountSetupTokenExpiry = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: true
                    ),
                    MagicLinkTokenHash = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    MagicLinkTokenExpiry = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: true
                    ),
                    PasswordResetTokenHash = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    PasswordResetTokenExpiry = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: true
                    ),
                    LastLoginAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FailedLoginAttempts = table.Column<int>(type: "int", nullable: false),
                    LockoutEnd = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PasswordLastChanged = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ProfileImageUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    UsernameLastChanged = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsTwoFactorEnabled = table.Column<bool>(
                        type: "bit",
                        nullable: false,
                        defaultValue: false
                    ),
                    TwoFactorSecret = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    BackupCodesJson = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    LastTwoFactorCodeUsed = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    LastTwoFactorCodeUsedAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: true
                    ),
                    AdminSettingsJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 10000,
                        nullable: true
                    ),
                    IsProcessingRestricted = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_Admins", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Admins_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "DashboardPresets",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Slug = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    Category = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ThemeDataJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 50000,
                        nullable: true
                    ),
                    AccentColor = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    PreviewImageUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    TagsJson = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_DashboardPresets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DashboardPresets_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "IdentityProviders",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Slug = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Protocol = table.Column<string>(
                        type: "nvarchar(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Authority = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    AuthorizationEndpoint = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    TokenEndpoint = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    UserInformationEndpoint = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ClientId = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    ClientSecretEncrypted = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    Scopes = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    RedirectUri = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SamlIdpEntityId = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SamlSsoUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SamlCertificate = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ClaimMappingJson = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    EnabledForAdmins = table.Column<bool>(type: "bit", nullable: false),
                    EnabledForUsers = table.Column<bool>(type: "bit", nullable: false),
                    IconUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ButtonColor = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ButtonLabel = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_IdentityProviders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IdentityProviders_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OAuthApplications",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DisplayName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    ClientId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    ClientSecretHash = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ClientType = table.Column<string>(
                        type: "nvarchar(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    RedirectUrisJson = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    PostLogoutRedirectUrisJson = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    AllowedScopes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    AllowedGrantTypes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    Protocol = table.Column<string>(
                        type: "nvarchar(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SamlSpEntityId = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SamlAcsUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SamlSpCertificate = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RequireConsent = table.Column<bool>(type: "bit", nullable: false),
                    RequirePkce = table.Column<bool>(type: "bit", nullable: false),
                    LogoUri = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    AccessTokenLifetimeMinutes = table.Column<int>(type: "int", nullable: false),
                    RefreshTokenLifetimeDays = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_OAuthApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OAuthApplications_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Roles",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NameEn = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    NameAr = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    Code = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    DescriptionEn = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DescriptionAr = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    IsDeletable = table.Column<bool>(type: "bit", nullable: false),
                    IsPermissionLocked = table.Column<bool>(type: "bit", nullable: false),
                    IsTenantSuperAdmin = table.Column<bool>(type: "bit", nullable: false),
                    IsDefaultRole = table.Column<bool>(type: "bit", nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_Roles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Roles_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantDomain",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Domain = table.Column<string>(
                        type: "nvarchar(253)",
                        maxLength: 253,
                        nullable: false
                    ),
                    Type = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    VerificationToken = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    VerifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RedirectTo = table.Column<string>(
                        type: "nvarchar(253)",
                        maxLength: 253,
                        nullable: true
                    ),
                    RedirectStatusCode = table.Column<int>(type: "int", nullable: true),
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
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantDomain", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantDomain_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantPermissions",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PermissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_TenantPermissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantPermissions_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalSchema: "identity",
                        principalTable: "Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_TenantPermissions_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantSettings",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VenueOperatorScopeMode = table.Column<int>(type: "int", nullable: false),
                    MaxAdmins = table.Column<int>(type: "int", nullable: false),
                    MaxRoles = table.Column<int>(type: "int", nullable: false),
                    MaxSubTenants = table.Column<int>(type: "int", nullable: false),
                    PasswordMinLength = table.Column<int>(type: "int", nullable: false),
                    PasswordRequireUppercase = table.Column<bool>(type: "bit", nullable: false),
                    PasswordRequireNumber = table.Column<bool>(type: "bit", nullable: false),
                    PasswordRequireSpecial = table.Column<bool>(type: "bit", nullable: false),
                    PasswordExpiryDays = table.Column<int>(type: "int", nullable: true),
                    LoginLockoutThreshold = table.Column<int>(type: "int", nullable: false),
                    LoginLockoutMinutes = table.Column<int>(type: "int", nullable: false),
                    Require2FA = table.Column<bool>(type: "bit", nullable: false),
                    AuditRetentionDays = table.Column<int>(type: "int", nullable: false),
                    AuditEnabled = table.Column<bool>(type: "bit", nullable: false),
                    LogoUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    PrimaryColor = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    CompanyName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    SecondaryColor = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    FaviconUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    LoginHeadline = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    LoginSubtitle = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IdentityProviderMode = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    LoginBrandingJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    DashboardThemeJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    DraftDashboardThemeJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    AllowedLayoutsJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 5000,
                        nullable: true
                    ),
                    AllowAdminThemeOverride = table.Column<bool>(type: "bit", nullable: false),
                    AllowedAdminSettingsJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 5000,
                        nullable: true
                    ),
                    DraftBrandingJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    LoginTextOverridesJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 10000,
                        nullable: true
                    ),
                    CustomFeaturesJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 5000,
                        nullable: true
                    ),
                    SlotConfigJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 10000,
                        nullable: true
                    ),
                    AuthPagesBrandingJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 15000,
                        nullable: true
                    ),
                    DraftAuthPagesBrandingJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 15000,
                        nullable: true
                    ),
                    TermsOfServiceUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    PrivacyPolicyUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SettingsVersion = table.Column<int>(type: "int", nullable: false),
                    IsSafeMode = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_TenantSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantSettings_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "UserGroups",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NameEn = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    NameAr = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Code = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DescriptionEn = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DescriptionAr = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_UserGroups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserGroups_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Users",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FirstName = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    LastName = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    MiddleName = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    BirthDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Email = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    NationalId = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    Gender = table.Column<int>(type: "int", nullable: true),
                    ImagePath = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    Country = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    Government = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    City = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    PhoneNumber = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    Username = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    PasswordHash = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Providers = table.Column<int>(type: "int", nullable: false),
                    IsEmailVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsPhoneVerified = table.Column<bool>(type: "bit", nullable: false),
                    LastLoginAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FailedLoginAttempts = table.Column<int>(type: "int", nullable: false),
                    LockoutEnd = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TwoFactorSecret = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    IsTwoFactorEnabled = table.Column<bool>(
                        type: "bit",
                        nullable: false,
                        defaultValue: false
                    ),
                    BackupCodesJson = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    LastTwoFactorCodeUsed = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    LastTwoFactorCodeUsedAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: true
                    ),
                    IsProcessingRestricted = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_Users", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Users_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "MenuItems",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Slug = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    NameEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    NameAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Href = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    Icon = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    Order = table.Column<int>(type: "int", nullable: false),
                    ParentMenuItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Resource = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    TenantScopeJson = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    RequiresPlatformContext = table.Column<bool>(type: "bit", nullable: false),
                    RequiresTenantContext = table.Column<bool>(
                        type: "bit",
                        nullable: false,
                        defaultValue: false
                    ),
                    FeatureFlag = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    WorkspaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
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
                    table.PrimaryKey("PK_MenuItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MenuItems_MenuItems_ParentMenuItemId",
                        column: x => x.ParentMenuItemId,
                        principalSchema: "identity",
                        principalTable: "MenuItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_MenuItems_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalSchema: "identity",
                        principalTable: "Workspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OpenIddictTokens",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ApplicationId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    AuthorizationId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    ConcurrencyToken = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    CreationDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpirationDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Payload = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Properties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RedemptionDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReferenceId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    Subject = table.Column<string>(
                        type: "nvarchar(400)",
                        maxLength: 400,
                        nullable: true
                    ),
                    Type = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpenIddictTokens_OpenIddictApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "identity",
                        principalTable: "OpenIddictApplications",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_OpenIddictTokens_OpenIddictAuthorizations_AuthorizationId",
                        column: x => x.AuthorizationId,
                        principalSchema: "identity",
                        principalTable: "OpenIddictAuthorizations",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AdminPasskeys",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CredentialId = table.Column<string>(
                        type: "nvarchar(1024)",
                        maxLength: 1024,
                        nullable: false
                    ),
                    PublicKey = table.Column<string>(
                        type: "nvarchar(2048)",
                        maxLength: 2048,
                        nullable: false
                    ),
                    SignatureCounter = table.Column<long>(type: "bigint", nullable: false),
                    Aaguid = table.Column<string>(
                        type: "nvarchar(36)",
                        maxLength: 36,
                        nullable: true
                    ),
                    DeviceName = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    AttestationType = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    Transports = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    LastUsedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDiscoverable = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_AdminPasskeys", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminPasskeys_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AdminWorkspacePins",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WorkspaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    PinnedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_AdminWorkspacePins", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminWorkspacePins_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_AdminWorkspacePins_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalSchema: "identity",
                        principalTable: "Workspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OperationalScopeGrants",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetKind = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    TargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GrantedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Reason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    GrantedByAdminId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    IsRevoked = table.Column<bool>(type: "bit", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_OperationalScopeGrants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OperationalScopeGrants_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_OperationalScopeGrants_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "QrLoginSessions",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionToken = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    InitiatorIp = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    InitiatorUserAgent = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ApprovedByAdminId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AccessToken = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    RefreshTokenValue = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    TokenExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_QrLoginSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QrLoginSessions_Admins_ApprovedByAdminId",
                        column: x => x.ApprovedByAdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ScopeGrants",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PermissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Scope = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Reason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    GrantedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GrantedByAdminId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    IsRevoked = table.Column<bool>(type: "bit", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_ScopeGrants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScopeGrants_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_ScopeGrants_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalSchema: "identity",
                        principalTable: "Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "SettingsAuditLogs",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChangedByAdminId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    ChangeType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    PreviousValueJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NewValueJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_SettingsAuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SettingsAuditLogs_Admins_ChangedByAdminId",
                        column: x => x.ChangedByAdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_SettingsAuditLogs_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantMemberships",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberTenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EffectiveRoleCode = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    GrantedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GrantedByAdminId = table.Column<Guid>(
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
                    table.PrimaryKey("PK_TenantMemberships", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantMemberships_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_TenantMemberships_Tenants_MemberTenantId",
                        column: x => x.MemberTenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantThemeFavorites",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoginThemeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FavoritedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_TenantThemeFavorites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantThemeFavorites_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_TenantThemeFavorites_LoginThemes_LoginThemeId",
                        column: x => x.LoginThemeId,
                        principalSchema: "identity",
                        principalTable: "LoginThemes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_TenantThemeFavorites_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ThemeApplyLogs",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoginThemeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ThemeSlug = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    AppliedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PreviousThemeSlug = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    WasPublished = table.Column<bool>(type: "bit", nullable: false),
                    MergeMode = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_ThemeApplyLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ThemeApplyLogs_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_ThemeApplyLogs_LoginThemes_LoginThemeId",
                        column: x => x.LoginThemeId,
                        principalSchema: "identity",
                        principalTable: "LoginThemes",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_ThemeApplyLogs_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "WebAuthnChallenges",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Challenge = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CeremonyType = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsUsed = table.Column<bool>(type: "bit", nullable: false),
                    Origin = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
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
                    table.PrimaryKey("PK_WebAuthnChallenges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WebAuthnChallenges_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AdminRoles",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InheritToChildren = table.Column<bool>(type: "bit", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AssignedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_AdminRoles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminRoles_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_AdminRoles_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "identity",
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_AdminRoles_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PermissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScopeOverride = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    RestrictedFieldsJson = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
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
                    table.PrimaryKey("PK_RolePermissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RolePermissions_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalSchema: "identity",
                        principalTable: "Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_RolePermissions_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "identity",
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AdminUserGroups",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserGroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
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
                    table.PrimaryKey("PK_AdminUserGroups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminUserGroups_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_AdminUserGroups_UserGroups_UserGroupId",
                        column: x => x.UserGroupId,
                        principalSchema: "identity",
                        principalTable: "UserGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "UserGroupRestrictions",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserGroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PermissionCode = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    RestrictedFieldsJson = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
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
                    table.PrimaryKey("PK_UserGroupRestrictions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserGroupRestrictions_UserGroups_UserGroupId",
                        column: x => x.UserGroupId,
                        principalSchema: "identity",
                        principalTable: "UserGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "UserGroupRoles",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserGroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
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
                    table.PrimaryKey("PK_UserGroupRoles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserGroupRoles_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "identity",
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_UserGroupRoles_UserGroups_UserGroupId",
                        column: x => x.UserGroupId,
                        principalSchema: "identity",
                        principalTable: "UserGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "DeviceRegistrations",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeviceIdentifier = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DeviceName = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    Platform = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    PushToken = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    RegisteredAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastSeenAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsRevoked = table.Column<bool>(type: "bit", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_DeviceRegistrations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeviceRegistrations_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_DeviceRegistrations_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ExternalLogins",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProviderName = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    ProviderKey = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    Email = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    DisplayName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    IdentityProviderId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    LinkedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastUsedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_ExternalLogins", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExternalLogins_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_ExternalLogins_IdentityProviders_IdentityProviderId",
                        column: x => x.IdentityProviderId,
                        principalSchema: "identity",
                        principalTable: "IdentityProviders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_ExternalLogins_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OtpCodes",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    Purpose = table.Column<int>(type: "int", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    MaxAttempts = table.Column<int>(type: "int", nullable: false),
                    IsUsed = table.Column<bool>(type: "bit", nullable: false),
                    Email = table.Column<string>(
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
                    table.PrimaryKey("PK_OtpCodes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OtpCodes_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_OtpCodes_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "RefreshTokens",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ImpersonatorAdminId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    Token = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReplacedByToken = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    RevokedReason = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    DeviceInfo = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IpAddress = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    StaySignedIn = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_RefreshTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RefreshTokens_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_RefreshTokens_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "RoleMenuItems",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MenuItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsVisible = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_RoleMenuItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoleMenuItems_MenuItems_MenuItemId",
                        column: x => x.MenuItemId,
                        principalSchema: "identity",
                        principalTable: "MenuItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_RoleMenuItems_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "identity",
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantMenuOverrides",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MenuItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Scope = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    NameEnOverride = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    NameArOverride = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    OrderOverride = table.Column<int>(type: "int", nullable: true),
                    ParentMenuItemIdOverride = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    IsHidden = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_TenantMenuOverrides", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantMenuOverrides_MenuItems_MenuItemId",
                        column: x => x.MenuItemId,
                        principalSchema: "identity",
                        principalTable: "MenuItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminPasskeys_AdminId",
                schema: "identity",
                table: "AdminPasskeys",
                column: "AdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminPasskeys_CredentialId",
                schema: "identity",
                table: "AdminPasskeys",
                column: "CredentialId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminRoles_AdminId",
                schema: "identity",
                table: "AdminRoles",
                column: "AdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminRoles_AdminId_RoleId_TenantId",
                schema: "identity",
                table: "AdminRoles",
                columns: new[] { "AdminId", "RoleId", "TenantId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminRoles_ExpiresAt",
                schema: "identity",
                table: "AdminRoles",
                column: "ExpiresAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminRoles_IsDeleted",
                schema: "identity",
                table: "AdminRoles",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminRoles_RoleId",
                schema: "identity",
                table: "AdminRoles",
                column: "RoleId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminRoles_TenantId",
                schema: "identity",
                table: "AdminRoles",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Admins_AccountSetupTokenHash",
                schema: "identity",
                table: "Admins",
                column: "AccountSetupTokenHash"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Admins_Email",
                schema: "identity",
                table: "Admins",
                column: "Email"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Admins_IsActive",
                schema: "identity",
                table: "Admins",
                column: "IsActive"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Admins_IsDeleted",
                schema: "identity",
                table: "Admins",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Admins_MagicLinkTokenHash",
                schema: "identity",
                table: "Admins",
                column: "MagicLinkTokenHash"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Admins_PasswordResetTokenHash",
                schema: "identity",
                table: "Admins",
                column: "PasswordResetTokenHash"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Admins_TenantId",
                schema: "identity",
                table: "Admins",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Admins_TenantId_Email",
                schema: "identity",
                table: "Admins",
                columns: new[] { "TenantId", "Email" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Admins_TenantId_IsActive_IsDeleted",
                schema: "identity",
                table: "Admins",
                columns: new[] { "TenantId", "IsActive", "IsDeleted" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Admins_Username",
                schema: "identity",
                table: "Admins",
                column: "Username",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminUserGroups_AdminId",
                schema: "identity",
                table: "AdminUserGroups",
                column: "AdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminUserGroups_AdminId_UserGroupId",
                schema: "identity",
                table: "AdminUserGroups",
                columns: new[] { "AdminId", "UserGroupId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminUserGroups_IsDeleted",
                schema: "identity",
                table: "AdminUserGroups",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminUserGroups_UserGroupId",
                schema: "identity",
                table: "AdminUserGroups",
                column: "UserGroupId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminWorkspacePins_AdminId_TenantId",
                schema: "identity",
                table: "AdminWorkspacePins",
                columns: new[] { "AdminId", "TenantId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminWorkspacePins_AdminId_TenantId_WorkspaceId",
                schema: "identity",
                table: "AdminWorkspacePins",
                columns: new[] { "AdminId", "TenantId", "WorkspaceId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminWorkspacePins_WorkspaceId",
                schema: "identity",
                table: "AdminWorkspacePins",
                column: "WorkspaceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_CorrelationId",
                schema: "identity",
                table: "AuditLogs",
                column: "CorrelationId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Endpoint_Timestamp",
                schema: "identity",
                table: "AuditLogs",
                columns: new[] { "Endpoint", "Timestamp" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EventType",
                schema: "identity",
                table: "AuditLogs",
                column: "EventType"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EventType_Timestamp",
                schema: "identity",
                table: "AuditLogs",
                columns: new[] { "EventType", "Timestamp" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_TenantId",
                schema: "identity",
                table: "AuditLogs",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_TenantId_Timestamp",
                schema: "identity",
                table: "AuditLogs",
                columns: new[] { "TenantId", "Timestamp" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Timestamp",
                schema: "identity",
                table: "AuditLogs",
                column: "Timestamp"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_UserId",
                schema: "identity",
                table: "AuditLogs",
                column: "UserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DashboardPresets_Category",
                schema: "identity",
                table: "DashboardPresets",
                column: "Category"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DashboardPresets_IsDeleted",
                schema: "identity",
                table: "DashboardPresets",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DashboardPresets_IsSystem",
                schema: "identity",
                table: "DashboardPresets",
                column: "IsSystem"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DashboardPresets_Slug",
                schema: "identity",
                table: "DashboardPresets",
                column: "Slug",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_DashboardPresets_TenantId",
                schema: "identity",
                table: "DashboardPresets",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DashboardPresets_TenantId_IsDeleted_IsActive",
                schema: "identity",
                table: "DashboardPresets",
                columns: new[] { "TenantId", "IsDeleted", "IsActive" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_DeviceRegistrations_AdminId",
                schema: "identity",
                table: "DeviceRegistrations",
                column: "AdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DeviceRegistrations_DeviceIdentifier",
                schema: "identity",
                table: "DeviceRegistrations",
                column: "DeviceIdentifier",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_DeviceRegistrations_IsDeleted",
                schema: "identity",
                table: "DeviceRegistrations",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DeviceRegistrations_UserId",
                schema: "identity",
                table: "DeviceRegistrations",
                column: "UserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ExternalLogins_AdminId",
                schema: "identity",
                table: "ExternalLogins",
                column: "AdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ExternalLogins_IdentityProviderId",
                schema: "identity",
                table: "ExternalLogins",
                column: "IdentityProviderId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ExternalLogins_ProviderName_ProviderKey",
                schema: "identity",
                table: "ExternalLogins",
                columns: new[] { "ProviderName", "ProviderKey" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ExternalLogins_UserId",
                schema: "identity",
                table: "ExternalLogins",
                column: "UserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_IdentityProviders_EnabledForAdmins",
                schema: "identity",
                table: "IdentityProviders",
                column: "EnabledForAdmins"
            );

            migrationBuilder.CreateIndex(
                name: "IX_IdentityProviders_EnabledForUsers",
                schema: "identity",
                table: "IdentityProviders",
                column: "EnabledForUsers"
            );

            migrationBuilder.CreateIndex(
                name: "IX_IdentityProviders_Slug_TenantId",
                schema: "identity",
                table: "IdentityProviders",
                columns: new[] { "Slug", "TenantId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_IdentityProviders_TenantId",
                schema: "identity",
                table: "IdentityProviders",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_identity_InboxMessages_ProcessedOn",
                schema: "identity",
                table: "InboxMessages",
                column: "ProcessedOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemePurchases_LoginThemeId",
                schema: "identity",
                table: "LoginThemePurchases",
                column: "LoginThemeId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemePurchases_TenantId",
                schema: "identity",
                table: "LoginThemePurchases",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemePurchases_TenantId_LoginThemeId",
                schema: "identity",
                table: "LoginThemePurchases",
                columns: new[] { "TenantId", "LoginThemeId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_Category",
                schema: "identity",
                table: "LoginThemes",
                column: "Category"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsActive",
                schema: "identity",
                table: "LoginThemes",
                column: "IsActive"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsActive_LikeCount",
                schema: "identity",
                table: "LoginThemes",
                columns: new[] { "IsActive", "LikeCount" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsActive_UsageCount",
                schema: "identity",
                table: "LoginThemes",
                columns: new[] { "IsActive", "UsageCount" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsFeatured",
                schema: "identity",
                table: "LoginThemes",
                column: "IsFeatured"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsNew",
                schema: "identity",
                table: "LoginThemes",
                column: "IsNew"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_MinTierLevel",
                schema: "identity",
                table: "LoginThemes",
                column: "MinTierLevel"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_PricingType",
                schema: "identity",
                table: "LoginThemes",
                column: "PricingType"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_Slug",
                schema: "identity",
                table: "LoginThemes",
                column: "Slug",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_TargetIndustry",
                schema: "identity",
                table: "LoginThemes",
                column: "TargetIndustry"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MenuItems_IsDeleted",
                schema: "identity",
                table: "MenuItems",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MenuItems_ParentMenuItemId",
                schema: "identity",
                table: "MenuItems",
                column: "ParentMenuItemId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MenuItems_Slug",
                schema: "identity",
                table: "MenuItems",
                column: "Slug",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_MenuItems_WorkspaceId",
                schema: "identity",
                table: "MenuItems",
                column: "WorkspaceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_NotificationPreferences_UserId_Channel_Category",
                schema: "identity",
                table: "NotificationPreferences",
                columns: new[] { "UserId", "Channel", "Category" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OAuthApplications_ClientId",
                schema: "identity",
                table: "OAuthApplications",
                column: "ClientId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OAuthApplications_TenantId",
                schema: "identity",
                table: "OAuthApplications",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictApplications_ClientId",
                schema: "identity",
                table: "OpenIddictApplications",
                column: "ClientId",
                unique: true,
                filter: "[ClientId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictAuthorizations_ApplicationId_Status_Subject_Type",
                schema: "identity",
                table: "OpenIddictAuthorizations",
                columns: new[] { "ApplicationId", "Status", "Subject", "Type" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictScopes_Name",
                schema: "identity",
                table: "OpenIddictScopes",
                column: "Name",
                unique: true,
                filter: "[Name] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_ApplicationId_Status_Subject_Type",
                schema: "identity",
                table: "OpenIddictTokens",
                columns: new[] { "ApplicationId", "Status", "Subject", "Type" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_AuthorizationId",
                schema: "identity",
                table: "OpenIddictTokens",
                column: "AuthorizationId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_ReferenceId",
                schema: "identity",
                table: "OpenIddictTokens",
                column: "ReferenceId",
                unique: true,
                filter: "[ReferenceId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OperationalScopeGrants_AdminId_TenantId_TargetKind_TargetId_IsRevoked",
                schema: "identity",
                table: "OperationalScopeGrants",
                columns: new[] { "AdminId", "TenantId", "TargetKind", "TargetId", "IsRevoked" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OperationalScopeGrants_ExpiresAt",
                schema: "identity",
                table: "OperationalScopeGrants",
                column: "ExpiresAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OperationalScopeGrants_IsDeleted",
                schema: "identity",
                table: "OperationalScopeGrants",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OperationalScopeGrants_TenantId",
                schema: "identity",
                table: "OperationalScopeGrants",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OtpCodes_AdminId",
                schema: "identity",
                table: "OtpCodes",
                column: "AdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OtpCodes_Email_Purpose_ExpiresAt",
                schema: "identity",
                table: "OtpCodes",
                columns: new[] { "Email", "Purpose", "ExpiresAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OtpCodes_ExpiresAt",
                schema: "identity",
                table: "OtpCodes",
                column: "ExpiresAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OtpCodes_UserId",
                schema: "identity",
                table: "OtpCodes",
                column: "UserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_identity_OutboxMessages_ProcessedOn",
                schema: "identity",
                table: "OutboxMessages",
                column: "ProcessedOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_Category",
                schema: "identity",
                table: "Permissions",
                column: "Category"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_RequiredFeature",
                schema: "identity",
                table: "Permissions",
                column: "RequiredFeature"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_RequiredModule",
                schema: "identity",
                table: "Permissions",
                column: "RequiredModule"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_Resource_Action",
                schema: "identity",
                table: "Permissions",
                columns: new[] { "Resource", "Action" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_QrLoginSessions_ApprovedByAdminId",
                schema: "identity",
                table: "QrLoginSessions",
                column: "ApprovedByAdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_QrLoginSessions_ExpiresAt",
                schema: "identity",
                table: "QrLoginSessions",
                column: "ExpiresAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_QrLoginSessions_SessionToken",
                schema: "identity",
                table: "QrLoginSessions",
                column: "SessionToken",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_QrLoginSessions_Status",
                schema: "identity",
                table: "QrLoginSessions",
                column: "Status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_AdminId",
                schema: "identity",
                table: "RefreshTokens",
                column: "AdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_ExpiresAt",
                schema: "identity",
                table: "RefreshTokens",
                column: "ExpiresAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_Token",
                schema: "identity",
                table: "RefreshTokens",
                column: "Token",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId",
                schema: "identity",
                table: "RefreshTokens",
                column: "UserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RoleMenuItems_MenuItemId",
                schema: "identity",
                table: "RoleMenuItems",
                column: "MenuItemId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RoleMenuItems_RoleId",
                schema: "identity",
                table: "RoleMenuItems",
                column: "RoleId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RoleMenuItems_RoleId_MenuItemId",
                schema: "identity",
                table: "RoleMenuItems",
                columns: new[] { "RoleId", "MenuItemId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_IsDeleted",
                schema: "identity",
                table: "RolePermissions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_PermissionId",
                schema: "identity",
                table: "RolePermissions",
                column: "PermissionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_RoleId_PermissionId",
                schema: "identity",
                table: "RolePermissions",
                columns: new[] { "RoleId", "PermissionId" },
                unique: true,
                filter: "\"IsDeleted\" = 0"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Roles_Code_TenantId",
                schema: "identity",
                table: "Roles",
                columns: new[] { "Code", "TenantId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Roles_IsDeleted",
                schema: "identity",
                table: "Roles",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Roles_TenantId",
                schema: "identity",
                table: "Roles",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Roles_TenantId_IsDeleted",
                schema: "identity",
                table: "Roles",
                columns: new[] { "TenantId", "IsDeleted" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ScopeGrants_AdminId",
                schema: "identity",
                table: "ScopeGrants",
                column: "AdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ScopeGrants_AdminId_PermissionId_IsRevoked",
                schema: "identity",
                table: "ScopeGrants",
                columns: new[] { "AdminId", "PermissionId", "IsRevoked" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ScopeGrants_ExpiresAt",
                schema: "identity",
                table: "ScopeGrants",
                column: "ExpiresAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ScopeGrants_IsDeleted",
                schema: "identity",
                table: "ScopeGrants",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ScopeGrants_PermissionId",
                schema: "identity",
                table: "ScopeGrants",
                column: "PermissionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SettingsAuditLogs_ChangedByAdminId",
                schema: "identity",
                table: "SettingsAuditLogs",
                column: "ChangedByAdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SettingsAuditLogs_TenantId",
                schema: "identity",
                table: "SettingsAuditLogs",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SettingsAuditLogs_TenantId_ChangedAt",
                schema: "identity",
                table: "SettingsAuditLogs",
                columns: new[] { "TenantId", "ChangedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SettingsAuditLogs_TenantId_VersionNumber",
                schema: "identity",
                table: "SettingsAuditLogs",
                columns: new[] { "TenantId", "VersionNumber" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessions_ActiveCheckoutSessionId",
                schema: "identity",
                table: "SignupSessions",
                column: "ActiveCheckoutSessionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessions_Ref",
                schema: "identity",
                table: "SignupSessions",
                column: "Ref",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessions_Status_ExpiresAt",
                schema: "identity",
                table: "SignupSessions",
                columns: new[] { "Status", "ExpiresAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessions_TenantId",
                schema: "identity",
                table: "SignupSessions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantDomain_Domain",
                schema: "identity",
                table: "TenantDomain",
                column: "Domain",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantDomain_TenantId",
                schema: "identity",
                table: "TenantDomain",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantDomain_TenantId_IsPrimary",
                schema: "identity",
                table: "TenantDomain",
                columns: new[] { "TenantId", "IsPrimary" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantMemberships_AdminId",
                schema: "identity",
                table: "TenantMemberships",
                column: "AdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantMemberships_AdminId_MemberTenantId",
                schema: "identity",
                table: "TenantMemberships",
                columns: new[] { "AdminId", "MemberTenantId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantMemberships_ExpiresAt",
                schema: "identity",
                table: "TenantMemberships",
                column: "ExpiresAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantMemberships_IsDeleted",
                schema: "identity",
                table: "TenantMemberships",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantMemberships_MemberTenantId",
                schema: "identity",
                table: "TenantMemberships",
                column: "MemberTenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantMenuOverrides_AdminId",
                schema: "identity",
                table: "TenantMenuOverrides",
                column: "AdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantMenuOverrides_MenuItemId_TenantId_AdminId",
                schema: "identity",
                table: "TenantMenuOverrides",
                columns: new[] { "MenuItemId", "TenantId", "AdminId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL AND [AdminId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantMenuOverrides_Scope",
                schema: "identity",
                table: "TenantMenuOverrides",
                column: "Scope"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantMenuOverrides_TenantId",
                schema: "identity",
                table: "TenantMenuOverrides",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPermissions_PermissionId",
                schema: "identity",
                table: "TenantPermissions",
                column: "PermissionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPermissions_TenantId",
                schema: "identity",
                table: "TenantPermissions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPermissions_TenantId_PermissionId",
                schema: "identity",
                table: "TenantPermissions",
                columns: new[] { "TenantId", "PermissionId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_Code",
                schema: "identity",
                table: "Tenants",
                column: "Code",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_HierarchyPath",
                schema: "identity",
                table: "Tenants",
                column: "HierarchyPath"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_IsDeleted",
                schema: "identity",
                table: "Tenants",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_IsDeleted_HierarchyPath",
                schema: "identity",
                table: "Tenants",
                columns: new[] { "IsDeleted", "HierarchyPath" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_IsDeleted_ParentTenantId",
                schema: "identity",
                table: "Tenants",
                columns: new[] { "IsDeleted", "ParentTenantId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_ParentTenantId",
                schema: "identity",
                table: "Tenants",
                column: "ParentTenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSettings_TenantId",
                schema: "identity",
                table: "TenantSettings",
                column: "TenantId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantThemeFavorites_AdminId",
                schema: "identity",
                table: "TenantThemeFavorites",
                column: "AdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantThemeFavorites_AdminId_LoginThemeId",
                schema: "identity",
                table: "TenantThemeFavorites",
                columns: new[] { "AdminId", "LoginThemeId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantThemeFavorites_LoginThemeId",
                schema: "identity",
                table: "TenantThemeFavorites",
                column: "LoginThemeId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantThemeFavorites_TenantId",
                schema: "identity",
                table: "TenantThemeFavorites",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_AdminId",
                schema: "identity",
                table: "ThemeApplyLogs",
                column: "AdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_LoginThemeId",
                schema: "identity",
                table: "ThemeApplyLogs",
                column: "LoginThemeId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_TenantId",
                schema: "identity",
                table: "ThemeApplyLogs",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_TenantId_AppliedAt",
                schema: "identity",
                table: "ThemeApplyLogs",
                columns: new[] { "TenantId", "AppliedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_ThemeSlug",
                schema: "identity",
                table: "ThemeApplyLogs",
                column: "ThemeSlug"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserGroupRestrictions_IsDeleted",
                schema: "identity",
                table: "UserGroupRestrictions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserGroupRestrictions_UserGroupId",
                schema: "identity",
                table: "UserGroupRestrictions",
                column: "UserGroupId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserGroupRoles_IsDeleted",
                schema: "identity",
                table: "UserGroupRoles",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserGroupRoles_RoleId",
                schema: "identity",
                table: "UserGroupRoles",
                column: "RoleId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserGroupRoles_UserGroupId",
                schema: "identity",
                table: "UserGroupRoles",
                column: "UserGroupId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserGroupRoles_UserGroupId_RoleId",
                schema: "identity",
                table: "UserGroupRoles",
                columns: new[] { "UserGroupId", "RoleId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserGroups_IsActive",
                schema: "identity",
                table: "UserGroups",
                column: "IsActive"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserGroups_IsDeleted",
                schema: "identity",
                table: "UserGroups",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserGroups_TenantId",
                schema: "identity",
                table: "UserGroups",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserGroups_TenantId_Code",
                schema: "identity",
                table: "UserGroups",
                columns: new[] { "TenantId", "Code" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserNotifications_CreatedAt",
                schema: "identity",
                table: "UserNotifications",
                column: "CreatedAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserNotifications_UserId_IsRead_CreatedAt",
                schema: "identity",
                table: "UserNotifications",
                columns: new[] { "UserId", "IsRead", "CreatedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                schema: "identity",
                table: "Users",
                column: "Email",
                unique: true,
                filter: "[Email] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Users_IsDeleted",
                schema: "identity",
                table: "Users",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Users_PhoneNumber",
                schema: "identity",
                table: "Users",
                column: "PhoneNumber"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Users_TenantId",
                schema: "identity",
                table: "Users",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Users_TenantId_IsActive_IsDeleted",
                schema: "identity",
                table: "Users",
                columns: new[] { "TenantId", "IsActive", "IsDeleted" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Users_Username",
                schema: "identity",
                table: "Users",
                column: "Username",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_WebAuthnChallenges_AdminId_CeremonyType",
                schema: "identity",
                table: "WebAuthnChallenges",
                columns: new[] { "AdminId", "CeremonyType" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_WebAuthnChallenges_ExpiresAt",
                schema: "identity",
                table: "WebAuthnChallenges",
                column: "ExpiresAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Workspaces_IsDeleted",
                schema: "identity",
                table: "Workspaces",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Workspaces_IsEnabled",
                schema: "identity",
                table: "Workspaces",
                column: "IsEnabled"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Workspaces_Key",
                schema: "identity",
                table: "Workspaces",
                column: "Key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Workspaces_SortOrder",
                schema: "identity",
                table: "Workspaces",
                column: "SortOrder"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AdminPasskeys", schema: "identity");

            migrationBuilder.DropTable(name: "AdminRoles", schema: "identity");

            migrationBuilder.DropTable(name: "AdminUserGroups", schema: "identity");

            migrationBuilder.DropTable(name: "AdminWorkspacePins", schema: "identity");

            migrationBuilder.DropTable(name: "AuditLogs", schema: "identity");

            migrationBuilder.DropTable(name: "DashboardPresets", schema: "identity");

            migrationBuilder.DropTable(name: "DeviceRegistrations", schema: "identity");

            migrationBuilder.DropTable(name: "ExternalLogins", schema: "identity");

            migrationBuilder.DropTable(name: "InboxMessages", schema: "identity");

            migrationBuilder.DropTable(name: "LoginThemePurchases", schema: "identity");

            migrationBuilder.DropTable(name: "NotificationPreferences", schema: "identity");

            migrationBuilder.DropTable(name: "OAuthApplications", schema: "identity");

            migrationBuilder.DropTable(name: "OpenIddictScopes", schema: "identity");

            migrationBuilder.DropTable(name: "OpenIddictTokens", schema: "identity");

            migrationBuilder.DropTable(name: "OperationalScopeGrants", schema: "identity");

            migrationBuilder.DropTable(name: "OtpCodes", schema: "identity");

            migrationBuilder.DropTable(name: "OutboxMessages", schema: "identity");

            migrationBuilder.DropTable(name: "QrLoginSessions", schema: "identity");

            migrationBuilder.DropTable(name: "RefreshTokens", schema: "identity");

            migrationBuilder.DropTable(name: "RoleMenuItems", schema: "identity");

            migrationBuilder.DropTable(name: "RolePermissions", schema: "identity");

            migrationBuilder.DropTable(name: "ScopeGrants", schema: "identity");

            migrationBuilder.DropTable(name: "SettingsAuditLogs", schema: "identity");

            migrationBuilder.DropTable(name: "SignupSessions", schema: "identity");

            migrationBuilder.DropTable(name: "SystemSettings", schema: "identity");

            migrationBuilder.DropTable(name: "TenantDomain", schema: "identity");

            migrationBuilder.DropTable(name: "TenantMemberships", schema: "identity");

            migrationBuilder.DropTable(name: "TenantMenuOverrides", schema: "identity");

            migrationBuilder.DropTable(name: "TenantPermissions", schema: "identity");

            migrationBuilder.DropTable(name: "TenantSettings", schema: "identity");

            migrationBuilder.DropTable(name: "TenantThemeFavorites", schema: "identity");

            migrationBuilder.DropTable(name: "ThemeApplyLogs", schema: "identity");

            migrationBuilder.DropTable(name: "UserGroupRestrictions", schema: "identity");

            migrationBuilder.DropTable(name: "UserGroupRoles", schema: "identity");

            migrationBuilder.DropTable(name: "UserNotifications", schema: "identity");

            migrationBuilder.DropTable(name: "WebAuthnChallenges", schema: "identity");

            migrationBuilder.DropTable(name: "IdentityProviders", schema: "identity");

            migrationBuilder.DropTable(name: "OpenIddictAuthorizations", schema: "identity");

            migrationBuilder.DropTable(name: "Users", schema: "identity");

            migrationBuilder.DropTable(name: "MenuItems", schema: "identity");

            migrationBuilder.DropTable(name: "Permissions", schema: "identity");

            migrationBuilder.DropTable(name: "LoginThemes", schema: "identity");

            migrationBuilder.DropTable(name: "Roles", schema: "identity");

            migrationBuilder.DropTable(name: "UserGroups", schema: "identity");

            migrationBuilder.DropTable(name: "Admins", schema: "identity");

            migrationBuilder.DropTable(name: "OpenIddictApplications", schema: "identity");

            migrationBuilder.DropTable(name: "Workspaces", schema: "identity");

            migrationBuilder.DropTable(name: "Tenants", schema: "identity");
        }
    }
}
