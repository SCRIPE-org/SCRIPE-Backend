using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "entitlements");

            migrationBuilder.CreateTable(
                name: "AnalyticsReportPreferences",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Cadence = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    Email = table.Column<string>(
                        type: "nvarchar(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    IncludeTenantBreakdown = table.Column<bool>(type: "bit", nullable: false),
                    IncludeCohortAnalysis = table.Column<bool>(type: "bit", nullable: false),
                    IncludeHealthScores = table.Column<bool>(type: "bit", nullable: false),
                    IncludeForecasting = table.Column<bool>(type: "bit", nullable: false),
                    Currency = table.Column<string>(
                        type: "nvarchar(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    LastSentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_AnalyticsReportPreferences", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "AnalyticsSnapshots",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Month = table.Column<DateTime>(type: "datetime2", nullable: false),
                    MrrStart = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    MrrEnd = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    MrrNew = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    MrrExpansion = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    MrrContraction = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    MrrChurn = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    MrrReactivation = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    ActiveSubscriptions = table.Column<int>(type: "int", nullable: false),
                    NewSubscriptions = table.Column<int>(type: "int", nullable: false),
                    ChurnedSubscriptions = table.Column<int>(type: "int", nullable: false),
                    TrialSubscriptions = table.Column<int>(type: "int", nullable: false),
                    TrialConversions = table.Column<int>(type: "int", nullable: false),
                    TotalRevenue = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    Arpu = table.Column<decimal>(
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
                    AdminLoginCount = table.Column<int>(type: "int", nullable: false),
                    UserLoginCount = table.Column<int>(type: "int", nullable: false),
                    ActiveUserCount = table.Column<int>(type: "int", nullable: false),
                    TotalUserCount = table.Column<int>(type: "int", nullable: false),
                    ApiCallCount = table.Column<int>(type: "int", nullable: false),
                    HealthScore = table.Column<decimal>(
                        type: "decimal(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    PreviousHealthScore = table.Column<decimal>(
                        type: "decimal(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    AtRiskNotified = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_AnalyticsSnapshots", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "CommissionInvoices",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceNumber = table.Column<string>(
                        type: "nvarchar(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    SequenceNumber = table.Column<int>(type: "int", nullable: false),
                    PeriodStart = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PeriodEnd = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TotalCommission = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    Currency = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    DueDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PaidAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ChargeGateway = table.Column<string>(
                        type: "nvarchar(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    ChargeGatewayTxId = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    AutoChargeAttempts = table.Column<int>(type: "int", nullable: false),
                    LastChargeAttemptAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastChargeFailureReason = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    NextRetryAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Trigger = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    ConcurrencyStamp = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    Notes = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionInvoices", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "ConnectPlatformSettings",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GlobalCommissionRate = table.Column<decimal>(
                        type: "decimal(5,4)",
                        precision: 5,
                        scale: 4,
                        nullable: false
                    ),
                    DefaultPayoutDelayDays = table.Column<int>(type: "int", nullable: false),
                    ConnectEnabled = table.Column<bool>(type: "bit", nullable: false),
                    CommissionInvoiceThresholdAmount = table.Column<decimal>(
                        type: "decimal(10,2)",
                        nullable: false
                    ),
                    CommissionInvoiceGraceDays = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_ConnectPlatformSettings", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "DunningNotifications",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Stage = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SentToEmail = table.Column<string>(type: "nvarchar(max)", nullable: true),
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
                    table.PrimaryKey("PK_DunningNotifications", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "EditionCategories",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(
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
                        nullable: true
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DescriptionAr = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IconKey = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_EditionCategories", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "Features",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DisplayNameEn = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    DisplayNameAr = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    ValueType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DefaultValue = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    Module = table.Column<string>(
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
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsVisibleInUI = table.Column<bool>(type: "bit", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    IsMarketingOnly = table.Column<bool>(
                        type: "bit",
                        nullable: false,
                        defaultValue: false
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
                    table.PrimaryKey("PK_Features", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "InboxMessages",
                schema: "entitlements",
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
                name: "OperationalAlerts",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Severity = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    Detail = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    RecommendedAction = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResolvedBy = table.Column<string>(
                        type: "nvarchar(256)",
                        maxLength: 256,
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
                    table.PrimaryKey("PK_OperationalAlerts", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                schema: "entitlements",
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
                name: "PaymobEventLogs",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymobEventId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    EventType = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    ErrorMessage = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    AttemptCount = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    SafeMetadataJson = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    ProcessedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_PaymobEventLogs", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "PendingSignupSessions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    PaymentGateway = table.Column<string>(
                        type: "nvarchar(40)",
                        maxLength: 40,
                        nullable: false,
                        defaultValue: "Stripe"
                    ),
                    EditionId = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    BillingCycle = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    Currency = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    ContactEmail = table.Column<string>(
                        type: "nvarchar(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    CompanyName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TenantId = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    StripePaymentIntentId = table.Column<string>(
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
                    table.PrimaryKey("PK_PendingSignupSessions", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "PlatformLeads",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    ContactName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Email = table.Column<string>(
                        type: "nvarchar(320)",
                        maxLength: 320,
                        nullable: false
                    ),
                    Phone = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    EditionKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    Message = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    Source = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    RequestedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConvertedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConvertedToTenantId = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    AssignedToAdminId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    Notes = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    BusinessType = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    TeamSize = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    PrimaryPriority = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ParentLeadId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformLeads", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlatformLeads_PlatformLeads_ParentLeadId",
                        column: x => x.ParentLeadId,
                        principalSchema: "entitlements",
                        principalTable: "PlatformLeads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "QuotaCounters",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResourceType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Used = table.Column<int>(type: "int", nullable: false),
                    Reserved = table.Column<int>(type: "int", nullable: false),
                    Max = table.Column<int>(type: "int", nullable: false),
                    PoolRootTenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PoolMax = table.Column<int>(type: "int", nullable: false),
                    UsagePeriodStartUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_QuotaCounters", x => x.Id);
                    table.CheckConstraint(
                        "CK_QuotaCounters_Reserved_NonNegative",
                        "[Reserved] >= 0"
                    );
                    table.CheckConstraint("CK_QuotaCounters_Used_NonNegative", "[Used] >= 0");
                }
            );

            migrationBuilder.CreateTable(
                name: "RecurringBillingAttempts",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectType = table.Column<string>(
                        type: "nvarchar(40)",
                        maxLength: 40,
                        nullable: false
                    ),
                    Gateway = table.Column<string>(
                        type: "nvarchar(40)",
                        maxLength: 40,
                        nullable: false
                    ),
                    IdempotencyKey = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    BillingPeriodEndUtc = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: false
                    ),
                    Amount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    Currency = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    GatewayOrderId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    GatewayTransactionId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    FailureReason = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    ChargeStartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastReconciledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_RecurringBillingAttempts", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "SignupContentSettings",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    ContentMode = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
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
                    table.PrimaryKey("PK_SignupContentSettings", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "SignupCustomerLogos",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    AssetUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    IsRealData = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_SignupCustomerLogos", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "SignupSessionAnswers",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SignupSessionRef = table.Column<string>(
                        type: "nvarchar(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    QuestionKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    ValueJson = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    AnsweredAt = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_SignupSessionAnswers", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "SignupTrustMarks",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Kind = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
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
                        nullable: false
                    ),
                    IconKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    AssetUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    IsRealData = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_SignupTrustMarks", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "SignupWelcomeContents",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    HeadlineEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    HeadlineAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    SubcopyEn = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    SubcopyAr = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    CtaLabelEn = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    CtaLabelAr = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    TrustedByCount = table.Column<int>(type: "int", nullable: false),
                    TrustedByLabelEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    TrustedByLabelAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_SignupWelcomeContents", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "StripeEventLogs",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StripeEventId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    EventType = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    ErrorMessage = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    AttemptCount = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    SafeMetadataJson = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    ProcessedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_StripeEventLogs", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantFeatureDefinitions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DisplayNameEn = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    DisplayNameAr = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    ValueType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DefaultValue = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    Category = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_TenantFeatureDefinitions", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantPaymentGateways",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Gateway = table.Column<int>(type: "int", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    EncryptedApiKey = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    EncryptedSecretKey = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    EncryptedWebhookSecret = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    MerchantId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    DisplayLabel = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    IsTestMode = table.Column<bool>(type: "bit", nullable: false),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    LastVerifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_TenantPaymentGateways", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantPlans",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DisplayNameEn = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    DisplayNameAr = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    Tagline = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    IsPublic = table.Column<bool>(type: "bit", nullable: false),
                    IsRetired = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    BadgeText = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    Color = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    IconName = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    MaxSubscribers = table.Column<int>(type: "int", nullable: true),
                    MaxUsers = table.Column<int>(type: "int", nullable: false),
                    AllowMonthly = table.Column<bool>(type: "bit", nullable: false),
                    AllowYearly = table.Column<bool>(type: "bit", nullable: false),
                    AllowLifetime = table.Column<bool>(type: "bit", nullable: false),
                    AllowTrial = table.Column<bool>(type: "bit", nullable: false),
                    IsSelfServiceEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsContactSalesOnly = table.Column<bool>(type: "bit", nullable: false),
                    TrialDays = table.Column<int>(type: "int", nullable: false),
                    TrialIsFree = table.Column<bool>(type: "bit", nullable: false),
                    TrialDiscountPercent = table.Column<int>(type: "int", nullable: false),
                    GracePeriodDays = table.Column<int>(type: "int", nullable: false),
                    FallbackPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TierLevel = table.Column<int>(type: "int", nullable: false),
                    CurrentVersion = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_TenantPlans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantPlans_TenantPlans_FallbackPlanId",
                        column: x => x.FallbackPlanId,
                        principalSchema: "entitlements",
                        principalTable: "TenantPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantStripeAccounts",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StripeAccountId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: false
                    ),
                    AccountType = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    OnboardingStatus = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    ChargesEnabled = table.Column<bool>(type: "bit", nullable: false),
                    PayoutsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    OnboardingCompletedAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: true
                    ),
                    DisabledReason = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    DefaultCurrency = table.Column<string>(
                        type: "nvarchar(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    Country = table.Column<string>(
                        type: "nvarchar(2)",
                        maxLength: 2,
                        nullable: true
                    ),
                    CommissionRate = table.Column<decimal>(type: "decimal(5,4)", nullable: true),
                    PayoutDelayDays = table.Column<int>(type: "int", nullable: false),
                    LastPayoutAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TotalPayoutsAmount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    TotalPayoutsCount = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_TenantStripeAccounts", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "TrialNotifications",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Stage = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SentToEmail = table.Column<string>(
                        type: "nvarchar(256)",
                        maxLength: 256,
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
                    table.PrimaryKey("PK_TrialNotifications", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "CommissionChargeAttempts",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CommissionInvoiceId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    Gateway = table.Column<string>(
                        type: "nvarchar(40)",
                        maxLength: 40,
                        nullable: false
                    ),
                    IdempotencyKey = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Amount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    Currency = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    GatewayOrderId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    GatewayTransactionId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    FailureReason = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    ChargeStartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastReconciledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_CommissionChargeAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommissionChargeAttempts_CommissionInvoices_CommissionInvoiceId",
                        column: x => x.CommissionInvoiceId,
                        principalSchema: "entitlements",
                        principalTable: "CommissionInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CommissionLedgerEntries",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserSubscriptionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    PaymentTransactionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    CommissionInvoiceId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    Gateway = table.Column<string>(
                        type: "nvarchar(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    GatewayTransactionId = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    GrossAmount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CommissionRate = table.Column<decimal>(
                        type: "decimal(5,4)",
                        precision: 5,
                        scale: 4,
                        nullable: false
                    ),
                    CommissionAmount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    Currency = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionLedgerEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommissionLedgerEntries_CommissionInvoices_CommissionInvoiceId",
                        column: x => x.CommissionInvoiceId,
                        principalSchema: "entitlements",
                        principalTable: "CommissionInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Editions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DisplayNameEn = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    DisplayNameAr = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    Tagline = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    RecommendationLabels = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    IsRetired = table.Column<bool>(type: "bit", nullable: false),
                    EditionCategoryId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    TierLevel = table.Column<int>(type: "int", nullable: false),
                    CreatedByTenantId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    FallbackEditionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    OverflowPolicy = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false,
                        defaultValue: "Block"
                    ),
                    AllowMonthly = table.Column<bool>(type: "bit", nullable: false),
                    AllowYearly = table.Column<bool>(type: "bit", nullable: false),
                    AllowLifetime = table.Column<bool>(type: "bit", nullable: false),
                    AllowTrial = table.Column<bool>(type: "bit", nullable: false),
                    IsSelfServiceEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsContactSalesOnly = table.Column<bool>(type: "bit", nullable: false),
                    TrialDurationDays = table.Column<int>(type: "int", nullable: false),
                    TrialIsFree = table.Column<bool>(type: "bit", nullable: false),
                    TrialDiscountPercent = table.Column<int>(type: "int", nullable: false),
                    GracePeriodDays = table.Column<int>(type: "int", nullable: false),
                    MaxActiveSubscriptions = table.Column<int>(
                        type: "int",
                        nullable: false,
                        defaultValue: -1
                    ),
                    ConnectCommissionRate = table.Column<decimal>(
                        type: "decimal(5,4)",
                        nullable: true
                    ),
                    CurrentVersion = table.Column<int>(type: "int", nullable: false),
                    StripeProductId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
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
                    table.PrimaryKey("PK_Editions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Editions_EditionCategories_EditionCategoryId",
                        column: x => x.EditionCategoryId,
                        principalSchema: "entitlements",
                        principalTable: "EditionCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_Editions_Editions_FallbackEditionId",
                        column: x => x.FallbackEditionId,
                        principalSchema: "entitlements",
                        principalTable: "Editions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OnboardingQuestions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    EditionCategoryId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    QuestionType = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    MinSelections = table.Column<int>(type: "int", nullable: false),
                    MaxSelections = table.Column<int>(type: "int", nullable: false),
                    IsRequired = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    DependsOnQuestionKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    DependsOnAnswerValue = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    LabelEn = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    LabelAr = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    HintEn = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    HintAr = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IconKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_OnboardingQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OnboardingQuestions_EditionCategories_EditionCategoryId",
                        column: x => x.EditionCategoryId,
                        principalSchema: "entitlements",
                        principalTable: "EditionCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantFeatureOverrides",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FeatureId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Value = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    Reason = table.Column<string>(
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
                    table.PrimaryKey("PK_TenantFeatureOverrides", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantFeatureOverrides_Features_FeatureId",
                        column: x => x.FeatureId,
                        principalSchema: "entitlements",
                        principalTable: "Features",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "LeadActivities",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LeadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Summary = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    Note = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    FromStatus = table.Column<int>(type: "int", nullable: true),
                    ToStatus = table.Column<int>(type: "int", nullable: true),
                    ActorAdminId = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    ActorName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    OccurredAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeadActivities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeadActivities_PlatformLeads_LeadId",
                        column: x => x.LeadId,
                        principalSchema: "entitlements",
                        principalTable: "PlatformLeads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "LeadCommunicationLogs",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LeadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Subject = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    BodyHtml = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 100000,
                        nullable: false
                    ),
                    BodyText = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 8000,
                        nullable: false
                    ),
                    SentByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SentByAdminName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    RecipientEmail = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    RecipientName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ErrorMessage = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    TemplateKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SenderRole = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_LeadCommunicationLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeadCommunicationLogs_PlatformLeads_LeadId",
                        column: x => x.LeadId,
                        principalSchema: "entitlements",
                        principalTable: "PlatformLeads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantPlanFeatures",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantFeatureDefinitionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    Value = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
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
                    table.PrimaryKey("PK_TenantPlanFeatures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantPlanFeatures_TenantFeatureDefinitions_TenantFeatureDefinitionId",
                        column: x => x.TenantFeatureDefinitionId,
                        principalSchema: "entitlements",
                        principalTable: "TenantFeatureDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_TenantPlanFeatures_TenantPlans_TenantPlanId",
                        column: x => x.TenantPlanId,
                        principalSchema: "entitlements",
                        principalTable: "TenantPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantPlanPrices",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Currency = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    BillingCycle = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    Amount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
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
                    table.PrimaryKey("PK_TenantPlanPrices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantPlanPrices_TenantPlans_TenantPlanId",
                        column: x => x.TenantPlanId,
                        principalSchema: "entitlements",
                        principalTable: "TenantPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantPlanPromotions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DiscountType = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    DiscountValue = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    MaxRedemptions = table.Column<int>(type: "int", nullable: true),
                    CurrentRedemptions = table.Column<int>(type: "int", nullable: false),
                    StartsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    MinimumAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    ApplicableCycles = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    IsAutoApplied = table.Column<bool>(type: "bit", nullable: false),
                    IsStackable = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_TenantPlanPromotions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantPlanPromotions_TenantPlans_TenantPlanId",
                        column: x => x.TenantPlanId,
                        principalSchema: "entitlements",
                        principalTable: "TenantPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantPlanVersions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    ChangeNotes = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    FeatureValuesJson = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    PricingSnapshotJson = table.Column<string>(
                        type: "nvarchar(max)",
                        nullable: true
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    PublishedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ArchivedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_TenantPlanVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantPlanVersions_TenantPlans_TenantPlanId",
                        column: x => x.TenantPlanId,
                        principalSchema: "entitlements",
                        principalTable: "TenantPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "EditionFeatures",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EditionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FeatureId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Value = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    DisplayLabelEn = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DisplayLabelAr = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IsHighlight = table.Column<bool>(
                        type: "bit",
                        nullable: false,
                        defaultValue: false
                    ),
                    HighlightOrder = table.Column<int>(
                        type: "int",
                        nullable: false,
                        defaultValue: 0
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
                    table.PrimaryKey("PK_EditionFeatures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EditionFeatures_Editions_EditionId",
                        column: x => x.EditionId,
                        principalSchema: "entitlements",
                        principalTable: "Editions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_EditionFeatures_Features_FeatureId",
                        column: x => x.FeatureId,
                        principalSchema: "entitlements",
                        principalTable: "Features",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "EditionPrices",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EditionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Currency = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    BillingCycle = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    Amount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    StripePriceId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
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
                    table.PrimaryKey("PK_EditionPrices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EditionPrices_Editions_EditionId",
                        column: x => x.EditionId,
                        principalSchema: "entitlements",
                        principalTable: "Editions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "EditionPromotions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EditionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    Type = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    DiscountValue = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    DiscountCurrency = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: true
                    ),
                    DurationType = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    DurationMonths = table.Column<int>(type: "int", nullable: true),
                    DurationDays = table.Column<int>(type: "int", nullable: false),
                    ApplicableCycle = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    PromoCode = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    RequiresCode = table.Column<bool>(type: "bit", nullable: false),
                    ValidFrom = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ValidUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MaxRedemptions = table.Column<int>(type: "int", nullable: true),
                    CurrentRedemptions = table.Column<int>(type: "int", nullable: false),
                    FirstTimeOnly = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    StripeCouponId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    StripePromotionCodeId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    SyncStatus = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    SyncError = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    LastSyncedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_EditionPromotions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EditionPromotions_Editions_EditionId",
                        column: x => x.EditionId,
                        principalSchema: "entitlements",
                        principalTable: "Editions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "EditionVersions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EditionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    ChangeNotes = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    RolloutStrategy = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    ScheduledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CanaryPercentage = table.Column<int>(type: "int", nullable: true),
                    FeatureValuesJson = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    PricingSnapshotJson = table.Column<string>(
                        type: "nvarchar(max)",
                        maxLength: 8000,
                        nullable: true
                    ),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CanceledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_EditionVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EditionVersions_Editions_EditionId",
                        column: x => x.EditionId,
                        principalSchema: "entitlements",
                        principalTable: "Editions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "RecommendationRules",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    EditionCategoryId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    ConditionJson = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    RecommendedTierLevel = table.Column<int>(type: "int", nullable: true),
                    RecommendedEditionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    ScoreBonus = table.Column<int>(type: "int", nullable: false),
                    ReasonEn = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    ReasonAr = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_RecommendationRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecommendationRules_EditionCategories_EditionCategoryId",
                        column: x => x.EditionCategoryId,
                        principalSchema: "entitlements",
                        principalTable: "EditionCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_RecommendationRules_Editions_RecommendedEditionId",
                        column: x => x.RecommendedEditionId,
                        principalSchema: "entitlements",
                        principalTable: "Editions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TenantSubscriptions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EditionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TrialEndsAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GracePeriodEndsAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiryBehavior = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DowngradedFromEditionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    DowngradedFromType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    DowngradedFromEndDate = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: true
                    ),
                    DowngradedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SuspensionReason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    Currency = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    BaseAmount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    AdjustmentAmount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    TotalAmount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    TotalAmountUsd = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    ExchangeRateToUsd = table.Column<decimal>(
                        type: "decimal(18,6)",
                        precision: 18,
                        scale: 6,
                        nullable: false
                    ),
                    IsCustomPrice = table.Column<bool>(type: "bit", nullable: false),
                    NegotiatedAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    AppliedPromotionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    AppliedPromoCode = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    AppliedPromotionName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    PromotionDiscount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    PaymentGateway = table.Column<int>(type: "int", nullable: false),
                    GatewayCustomerId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    GatewaySubscriptionId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    GatewayCheckoutSessionId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    PromotionExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RefundType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    RefundAmount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    RefundedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RefundReason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_TenantSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptions_Editions_DowngradedFromEditionId",
                        column: x => x.DowngradedFromEditionId,
                        principalSchema: "entitlements",
                        principalTable: "Editions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_TenantSubscriptions_Editions_EditionId",
                        column: x => x.EditionId,
                        principalSchema: "entitlements",
                        principalTable: "Editions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OnboardingAnswerOptions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OnboardingQuestionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    Value = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    LabelEn = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    LabelAr = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    SublabelEn = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SublabelAr = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IconKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    SignalWeight = table.Column<int>(type: "int", nullable: false),
                    RelevanceBoost = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_OnboardingAnswerOptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OnboardingAnswerOptions_OnboardingQuestions_OnboardingQuestionId",
                        column: x => x.OnboardingQuestionId,
                        principalSchema: "entitlements",
                        principalTable: "OnboardingQuestions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OverrideCostAdjustments",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OverrideId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AmountUsd = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    Reason = table.Column<string>(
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
                    table.PrimaryKey("PK_OverrideCostAdjustments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OverrideCostAdjustments_TenantFeatureOverrides_OverrideId",
                        column: x => x.OverrideId,
                        principalSchema: "entitlements",
                        principalTable: "TenantFeatureOverrides",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "UserSubscriptions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TrialEndsAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsAutoRenew = table.Column<bool>(type: "bit", nullable: false),
                    ExternalRef = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    Notes = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    TenantPlanVersionNumber = table.Column<int>(type: "int", nullable: true),
                    PromotionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PromotionCode = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    DiscountAmount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    OriginalPrice = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    PaymentMethod = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ExternalPaymentId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    GracePeriodEndsAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SuspendedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsSelfService = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserSubscriptions_TenantPlanPromotions_PromotionId",
                        column: x => x.PromotionId,
                        principalSchema: "entitlements",
                        principalTable: "TenantPlanPromotions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_UserSubscriptions_TenantPlans_TenantPlanId",
                        column: x => x.TenantPlanId,
                        principalSchema: "entitlements",
                        principalTable: "TenantPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "GatewayPriceMappings",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EditionPriceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Gateway = table.Column<string>(
                        type: "nvarchar(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    GatewayProductId = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    GatewayPlanId = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    GatewayMetadata = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    LastVerifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_GatewayPriceMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GatewayPriceMappings_EditionPrices_EditionPriceId",
                        column: x => x.EditionPriceId,
                        principalSchema: "entitlements",
                        principalTable: "EditionPrices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PromotionRedemptions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PromotionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmailHash = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    RedeemedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_PromotionRedemptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PromotionRedemptions_EditionPromotions_PromotionId",
                        column: x => x.PromotionId,
                        principalSchema: "entitlements",
                        principalTable: "EditionPromotions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Invoices",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InvoiceNumber = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    SequenceNumber = table
                        .Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Currency = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    SubTotal = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    DiscountAmount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    TaxAmount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    Total = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DueDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PaidAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    BillingCycle = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    StripeInvoiceId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    StripePaymentIntentId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    PdfUrl = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    Notes = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invoices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Invoices_TenantSubscriptions_SubscriptionId",
                        column: x => x.SubscriptionId,
                        principalSchema: "entitlements",
                        principalTable: "TenantSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TrialSnapshots",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminCount = table.Column<int>(type: "int", nullable: false),
                    RoleCount = table.Column<int>(type: "int", nullable: false),
                    SubTenantCount = table.Column<int>(type: "int", nullable: false),
                    UserGroupCount = table.Column<int>(type: "int", nullable: false),
                    CapturedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_TrialSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrialSnapshots_TenantSubscriptions_SubscriptionId",
                        column: x => x.SubscriptionId,
                        principalSchema: "entitlements",
                        principalTable: "TenantSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OnboardingAnswerOptionConditions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnswerOptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DependsOnQuestionKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    MatchValuesRaw = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    MatchMode = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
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
                    table.PrimaryKey("PK_OnboardingAnswerOptionConditions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OnboardingAnswerOptionConditions_OnboardingAnswerOptions_AnswerOptionId",
                        column: x => x.AnswerOptionId,
                        principalSchema: "entitlements",
                        principalTable: "OnboardingAnswerOptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PlatformCommissions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserSubscriptionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    TenantStripeAccountId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    StripePaymentIntentId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: false
                    ),
                    StripeTransferId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    StripeChargeId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    GrossAmount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    CommissionAmount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    CommissionRate = table.Column<decimal>(
                        type: "decimal(5,4)",
                        precision: 5,
                        scale: 4,
                        nullable: false
                    ),
                    NetAmount = table.Column<decimal>(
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
                    Status = table.Column<string>(
                        type: "nvarchar(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    CollectedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RefundedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RefundedAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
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
                    table.PrimaryKey("PK_PlatformCommissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlatformCommissions_TenantStripeAccounts_TenantStripeAccountId",
                        column: x => x.TenantStripeAccountId,
                        principalSchema: "entitlements",
                        principalTable: "TenantStripeAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_PlatformCommissions_UserSubscriptions_UserSubscriptionId",
                        column: x => x.UserSubscriptionId,
                        principalSchema: "entitlements",
                        principalTable: "UserSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "InvoiceLineItems",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    UnitPrice = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    Total = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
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
                    table.PrimaryKey("PK_InvoiceLineItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvoiceLineItems_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "entitlements",
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PaymentTransactions",
                schema: "entitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Gateway = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    GatewayTransactionId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    GatewayCustomerId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    Amount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    Currency = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    FailureReason = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    GatewayResponse = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    ProcessedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_PaymentTransactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentTransactions_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "entitlements",
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_AdminId",
                schema: "entitlements",
                table: "AnalyticsReportPreferences",
                column: "AdminId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_Cadence",
                schema: "entitlements",
                table: "AnalyticsReportPreferences",
                column: "Cadence"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_IsDeleted",
                schema: "entitlements",
                table: "AnalyticsReportPreferences",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_HealthScore",
                schema: "entitlements",
                table: "AnalyticsSnapshots",
                column: "HealthScore"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_IsDeleted",
                schema: "entitlements",
                table: "AnalyticsSnapshots",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_Month",
                schema: "entitlements",
                table: "AnalyticsSnapshots",
                column: "Month"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_TenantId",
                schema: "entitlements",
                table: "AnalyticsSnapshots",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_TenantId_Month",
                schema: "entitlements",
                table: "AnalyticsSnapshots",
                columns: new[] { "TenantId", "Month" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_CommissionInvoiceId_Sequence",
                schema: "entitlements",
                table: "CommissionChargeAttempts",
                columns: new[] { "CommissionInvoiceId", "Sequence" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_GatewayOrderId",
                schema: "entitlements",
                table: "CommissionChargeAttempts",
                column: "GatewayOrderId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_GatewayTransactionId",
                schema: "entitlements",
                table: "CommissionChargeAttempts",
                column: "GatewayTransactionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_IdempotencyKey",
                schema: "entitlements",
                table: "CommissionChargeAttempts",
                column: "IdempotencyKey",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_IsDeleted",
                schema: "entitlements",
                table: "CommissionChargeAttempts",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_Status_ChargeStartedAt",
                schema: "entitlements",
                table: "CommissionChargeAttempts",
                columns: new[] { "Status", "ChargeStartedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_TenantId",
                schema: "entitlements",
                table: "CommissionChargeAttempts",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommissionInvoices_InvoiceNumber",
                schema: "entitlements",
                table: "CommissionInvoices",
                column: "InvoiceNumber",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommissionInvoices_Status_NextRetryAt",
                schema: "entitlements",
                table: "CommissionInvoices",
                columns: new[] { "Status", "NextRetryAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommissionInvoices_TenantId_Status",
                schema: "entitlements",
                table: "CommissionInvoices",
                columns: new[] { "TenantId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_CommissionInvoiceId",
                schema: "entitlements",
                table: "CommissionLedgerEntries",
                column: "CommissionInvoiceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_GatewayTransactionId",
                schema: "entitlements",
                table: "CommissionLedgerEntries",
                column: "GatewayTransactionId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_Status",
                schema: "entitlements",
                table: "CommissionLedgerEntries",
                column: "Status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_TenantId_Status",
                schema: "entitlements",
                table: "CommissionLedgerEntries",
                columns: new[] { "TenantId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ConnectPlatformSettings_IsDeleted",
                schema: "entitlements",
                table: "ConnectPlatformSettings",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionCategories_IsDeleted",
                schema: "entitlements",
                table: "EditionCategories",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionCategories_Name",
                schema: "entitlements",
                table: "EditionCategories",
                column: "Name",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionCategories_SortOrder",
                schema: "entitlements",
                table: "EditionCategories",
                column: "SortOrder"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_EditionId",
                schema: "entitlements",
                table: "EditionFeatures",
                column: "EditionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_EditionId_FeatureId",
                schema: "entitlements",
                table: "EditionFeatures",
                columns: new[] { "EditionId", "FeatureId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_FeatureId",
                schema: "entitlements",
                table: "EditionFeatures",
                column: "FeatureId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_IsDeleted",
                schema: "entitlements",
                table: "EditionFeatures",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionPrices_EditionId",
                schema: "entitlements",
                table: "EditionPrices",
                column: "EditionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionPrices_EditionId_Currency_BillingCycle",
                schema: "entitlements",
                table: "EditionPrices",
                columns: new[] { "EditionId", "Currency", "BillingCycle" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionPrices_IsDeleted",
                schema: "entitlements",
                table: "EditionPrices",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_EditionId",
                schema: "entitlements",
                table: "EditionPromotions",
                column: "EditionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_EditionId_PromoCode",
                schema: "entitlements",
                table: "EditionPromotions",
                columns: new[] { "EditionId", "PromoCode" },
                unique: true,
                filter: "[PromoCode] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_IsActive",
                schema: "entitlements",
                table: "EditionPromotions",
                column: "IsActive"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_IsDeleted",
                schema: "entitlements",
                table: "EditionPromotions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_StripeCouponId",
                schema: "entitlements",
                table: "EditionPromotions",
                column: "StripeCouponId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_SyncStatus",
                schema: "entitlements",
                table: "EditionPromotions",
                column: "SyncStatus"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Editions_CreatedByTenantId",
                schema: "entitlements",
                table: "Editions",
                column: "CreatedByTenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Editions_EditionCategoryId",
                schema: "entitlements",
                table: "Editions",
                column: "EditionCategoryId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Editions_FallbackEditionId",
                schema: "entitlements",
                table: "Editions",
                column: "FallbackEditionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Editions_IsDeleted",
                schema: "entitlements",
                table: "Editions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Editions_IsRetired",
                schema: "entitlements",
                table: "Editions",
                column: "IsRetired"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Editions_Name",
                schema: "entitlements",
                table: "Editions",
                column: "Name",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_EditionId_VersionNumber",
                schema: "entitlements",
                table: "EditionVersions",
                columns: new[] { "EditionId", "VersionNumber" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_IsDeleted",
                schema: "entitlements",
                table: "EditionVersions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_Status",
                schema: "entitlements",
                table: "EditionVersions",
                column: "Status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Features_Category",
                schema: "entitlements",
                table: "Features",
                column: "Category"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Features_IsDeleted",
                schema: "entitlements",
                table: "Features",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Features_Module",
                schema: "entitlements",
                table: "Features",
                column: "Module"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Features_Name",
                schema: "entitlements",
                table: "Features",
                column: "Name",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_GatewayPriceMappings_EditionPriceId_Gateway",
                schema: "entitlements",
                table: "GatewayPriceMappings",
                columns: new[] { "EditionPriceId", "Gateway" },
                unique: true,
                filter: "\"IsActive\" = 1"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GatewayPriceMappings_GatewayPlanId",
                schema: "entitlements",
                table: "GatewayPriceMappings",
                column: "GatewayPlanId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GatewayPriceMappings_GatewayProductId",
                schema: "entitlements",
                table: "GatewayPriceMappings",
                column: "GatewayProductId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_entitlements_InboxMessages_ProcessedOn",
                schema: "entitlements",
                table: "InboxMessages",
                column: "ProcessedOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLineItems_InvoiceId",
                schema: "entitlements",
                table: "InvoiceLineItems",
                column: "InvoiceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLineItems_IsDeleted",
                schema: "entitlements",
                table: "InvoiceLineItems",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_InvoiceNumber",
                schema: "entitlements",
                table: "Invoices",
                column: "InvoiceNumber",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_IsDeleted",
                schema: "entitlements",
                table: "Invoices",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_Status",
                schema: "entitlements",
                table: "Invoices",
                column: "Status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_StripeInvoiceId",
                schema: "entitlements",
                table: "Invoices",
                column: "StripeInvoiceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_SubscriptionId",
                schema: "entitlements",
                table: "Invoices",
                column: "SubscriptionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_TenantId",
                schema: "entitlements",
                table: "Invoices",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LeadActivities_LeadId_OccurredAt",
                schema: "entitlements",
                table: "LeadActivities",
                columns: new[] { "LeadId", "OccurredAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LeadCommunicationLogs_LeadId",
                schema: "entitlements",
                table: "LeadCommunicationLogs",
                column: "LeadId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LeadCommunicationLogs_SentAt",
                schema: "entitlements",
                table: "LeadCommunicationLogs",
                column: "SentAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LeadCommunicationLogs_SentByAdminId",
                schema: "entitlements",
                table: "LeadCommunicationLogs",
                column: "SentByAdminId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptionConditions_AnswerOptionId",
                schema: "entitlements",
                table: "OnboardingAnswerOptionConditions",
                column: "AnswerOptionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptionConditions_DependsOnQuestionKey",
                schema: "entitlements",
                table: "OnboardingAnswerOptionConditions",
                column: "DependsOnQuestionKey"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptionConditions_IsDeleted",
                schema: "entitlements",
                table: "OnboardingAnswerOptionConditions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptions_IsDeleted",
                schema: "entitlements",
                table: "OnboardingAnswerOptions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptions_OnboardingQuestionId_Value",
                schema: "entitlements",
                table: "OnboardingAnswerOptions",
                columns: new[] { "OnboardingQuestionId", "Value" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptions_SortOrder",
                schema: "entitlements",
                table: "OnboardingAnswerOptions",
                column: "SortOrder"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_EditionCategoryId",
                schema: "entitlements",
                table: "OnboardingQuestions",
                column: "EditionCategoryId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_IsDeleted",
                schema: "entitlements",
                table: "OnboardingQuestions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_Key",
                schema: "entitlements",
                table: "OnboardingQuestions",
                column: "Key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_SortOrder",
                schema: "entitlements",
                table: "OnboardingQuestions",
                column: "SortOrder"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_CreatedAt",
                schema: "entitlements",
                table: "OperationalAlerts",
                column: "CreatedAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_Severity",
                schema: "entitlements",
                table: "OperationalAlerts",
                column: "Severity"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_Status",
                schema: "entitlements",
                table: "OperationalAlerts",
                column: "Status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_Type",
                schema: "entitlements",
                table: "OperationalAlerts",
                column: "Type"
            );

            migrationBuilder.CreateIndex(
                name: "IX_entitlements_OutboxMessages_ProcessedOn",
                schema: "entitlements",
                table: "OutboxMessages",
                column: "ProcessedOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_IsDeleted",
                schema: "entitlements",
                table: "OverrideCostAdjustments",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_OverrideId",
                schema: "entitlements",
                table: "OverrideCostAdjustments",
                column: "OverrideId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_GatewayTransactionId",
                schema: "entitlements",
                table: "PaymentTransactions",
                column: "GatewayTransactionId",
                unique: true,
                filter: "[GatewayTransactionId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_InvoiceId",
                schema: "entitlements",
                table: "PaymentTransactions",
                column: "InvoiceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_IsDeleted",
                schema: "entitlements",
                table: "PaymentTransactions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_Status",
                schema: "entitlements",
                table: "PaymentTransactions",
                column: "Status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_TenantId",
                schema: "entitlements",
                table: "PaymentTransactions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymobEventLogs_IsDeleted",
                schema: "entitlements",
                table: "PaymobEventLogs",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymobEventLogs_PaymobEventId",
                schema: "entitlements",
                table: "PaymobEventLogs",
                column: "PaymobEventId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymobEventLogs_Status_ProcessedAt",
                schema: "entitlements",
                table: "PaymobEventLogs",
                columns: new[] { "Status", "ProcessedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PendingSignupSessions_ContactEmail",
                schema: "entitlements",
                table: "PendingSignupSessions",
                column: "ContactEmail"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PendingSignupSessions_IsDeleted",
                schema: "entitlements",
                table: "PendingSignupSessions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PendingSignupSessions_SessionId",
                schema: "entitlements",
                table: "PendingSignupSessions",
                column: "SessionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PendingSignupSessions_Status_ExpiresAt_IsDeleted",
                schema: "entitlements",
                table: "PendingSignupSessions",
                columns: new[] { "Status", "ExpiresAt", "IsDeleted" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PendingSignupSessions_Status_ModifiedAt_CreatedAt",
                schema: "entitlements",
                table: "PendingSignupSessions",
                columns: new[] { "Status", "ModifiedAt", "CreatedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_IsDeleted",
                schema: "entitlements",
                table: "PlatformCommissions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_Status",
                schema: "entitlements",
                table: "PlatformCommissions",
                column: "Status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_StripePaymentIntentId",
                schema: "entitlements",
                table: "PlatformCommissions",
                column: "StripePaymentIntentId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_TenantId",
                schema: "entitlements",
                table: "PlatformCommissions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_TenantId_CreatedAt",
                schema: "entitlements",
                table: "PlatformCommissions",
                columns: new[] { "TenantId", "CreatedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_TenantStripeAccountId",
                schema: "entitlements",
                table: "PlatformCommissions",
                column: "TenantStripeAccountId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_UserSubscriptionId",
                schema: "entitlements",
                table: "PlatformCommissions",
                column: "UserSubscriptionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_Email",
                schema: "entitlements",
                table: "PlatformLeads",
                column: "Email"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_Email_CompanyName_RequestedAt",
                schema: "entitlements",
                table: "PlatformLeads",
                columns: new[] { "Email", "CompanyName", "RequestedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_ParentLeadId",
                schema: "entitlements",
                table: "PlatformLeads",
                column: "ParentLeadId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_RequestedAt",
                schema: "entitlements",
                table: "PlatformLeads",
                column: "RequestedAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_Status",
                schema: "entitlements",
                table: "PlatformLeads",
                column: "Status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_PromotionId",
                schema: "entitlements",
                table: "PromotionRedemptions",
                column: "PromotionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_PromotionId_EmailHash",
                schema: "entitlements",
                table: "PromotionRedemptions",
                columns: new[] { "PromotionId", "EmailHash" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_RedeemedAt",
                schema: "entitlements",
                table: "PromotionRedemptions",
                column: "RedeemedAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_TenantId",
                schema: "entitlements",
                table: "PromotionRedemptions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_IsDeleted",
                schema: "entitlements",
                table: "QuotaCounters",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_PoolRootTenantId",
                schema: "entitlements",
                table: "QuotaCounters",
                column: "PoolRootTenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_PoolRootTenantId_ResourceType_IsDeleted",
                schema: "entitlements",
                table: "QuotaCounters",
                columns: new[] { "PoolRootTenantId", "ResourceType", "IsDeleted" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_TenantId",
                schema: "entitlements",
                table: "QuotaCounters",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_TenantId_ResourceType",
                schema: "entitlements",
                table: "QuotaCounters",
                columns: new[] { "TenantId", "ResourceType" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_EditionCategoryId",
                schema: "entitlements",
                table: "RecommendationRules",
                column: "EditionCategoryId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_IsDeleted",
                schema: "entitlements",
                table: "RecommendationRules",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_Priority",
                schema: "entitlements",
                table: "RecommendationRules",
                column: "Priority"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_RecommendedEditionId",
                schema: "entitlements",
                table: "RecommendationRules",
                column: "RecommendedEditionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_Gateway_Status_ChargeStartedAt",
                schema: "entitlements",
                table: "RecurringBillingAttempts",
                columns: new[] { "Gateway", "Status", "ChargeStartedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_GatewayOrderId",
                schema: "entitlements",
                table: "RecurringBillingAttempts",
                column: "GatewayOrderId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_GatewayTransactionId",
                schema: "entitlements",
                table: "RecurringBillingAttempts",
                column: "GatewayTransactionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_IdempotencyKey",
                schema: "entitlements",
                table: "RecurringBillingAttempts",
                column: "IdempotencyKey",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_IsDeleted",
                schema: "entitlements",
                table: "RecurringBillingAttempts",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_SubscriptionId_BillingPeriodEndUtc",
                schema: "entitlements",
                table: "RecurringBillingAttempts",
                columns: new[] { "SubscriptionId", "BillingPeriodEndUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_TenantId",
                schema: "entitlements",
                table: "RecurringBillingAttempts",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupContentSettings_Key",
                schema: "entitlements",
                table: "SignupContentSettings",
                column: "Key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupCustomerLogos_IsDeleted",
                schema: "entitlements",
                table: "SignupCustomerLogos",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupCustomerLogos_Key",
                schema: "entitlements",
                table: "SignupCustomerLogos",
                column: "Key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupCustomerLogos_SortOrder",
                schema: "entitlements",
                table: "SignupCustomerLogos",
                column: "SortOrder"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessionAnswers_IsDeleted",
                schema: "entitlements",
                table: "SignupSessionAnswers",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessionAnswers_SignupSessionRef",
                schema: "entitlements",
                table: "SignupSessionAnswers",
                column: "SignupSessionRef"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessionAnswers_SignupSessionRef_QuestionKey",
                schema: "entitlements",
                table: "SignupSessionAnswers",
                columns: new[] { "SignupSessionRef", "QuestionKey" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupTrustMarks_IsDeleted",
                schema: "entitlements",
                table: "SignupTrustMarks",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupTrustMarks_Key",
                schema: "entitlements",
                table: "SignupTrustMarks",
                column: "Key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupTrustMarks_SortOrder",
                schema: "entitlements",
                table: "SignupTrustMarks",
                column: "SortOrder"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupWelcomeContents_IsDeleted",
                schema: "entitlements",
                table: "SignupWelcomeContents",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SignupWelcomeContents_Key",
                schema: "entitlements",
                table: "SignupWelcomeContents",
                column: "Key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_StripeEventLogs_IsDeleted",
                schema: "entitlements",
                table: "StripeEventLogs",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_StripeEventLogs_Status_ProcessedAt",
                schema: "entitlements",
                table: "StripeEventLogs",
                columns: new[] { "Status", "ProcessedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_StripeEventLogs_StripeEventId",
                schema: "entitlements",
                table: "StripeEventLogs",
                column: "StripeEventId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_IsDeleted",
                schema: "entitlements",
                table: "TenantFeatureDefinitions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_TenantId",
                schema: "entitlements",
                table: "TenantFeatureDefinitions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_TenantId_Key",
                schema: "entitlements",
                table: "TenantFeatureDefinitions",
                columns: new[] { "TenantId", "Key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_FeatureId",
                schema: "entitlements",
                table: "TenantFeatureOverrides",
                column: "FeatureId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_IsDeleted",
                schema: "entitlements",
                table: "TenantFeatureOverrides",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_TenantId",
                schema: "entitlements",
                table: "TenantFeatureOverrides",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_TenantId_FeatureId",
                schema: "entitlements",
                table: "TenantFeatureOverrides",
                columns: new[] { "TenantId", "FeatureId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPaymentGateways_TenantId_Gateway",
                schema: "entitlements",
                table: "TenantPaymentGateways",
                columns: new[] { "TenantId", "Gateway" },
                unique: true,
                filter: "\"IsDeleted\" = 0"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TenantFeatureDefinitionId",
                schema: "entitlements",
                table: "TenantPlanFeatures",
                column: "TenantFeatureDefinitionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TenantPlanId",
                schema: "entitlements",
                table: "TenantPlanFeatures",
                column: "TenantPlanId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TenantPlanId_TenantFeatureDefinitionId",
                schema: "entitlements",
                table: "TenantPlanFeatures",
                columns: new[] { "TenantPlanId", "TenantFeatureDefinitionId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPrices_TenantPlanId",
                schema: "entitlements",
                table: "TenantPlanPrices",
                column: "TenantPlanId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPrices_TenantPlanId_Currency_BillingCycle",
                schema: "entitlements",
                table: "TenantPlanPrices",
                columns: new[] { "TenantPlanId", "Currency", "BillingCycle" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_IsDeleted",
                schema: "entitlements",
                table: "TenantPlanPromotions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_TenantId",
                schema: "entitlements",
                table: "TenantPlanPromotions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_TenantId_Code",
                schema: "entitlements",
                table: "TenantPlanPromotions",
                columns: new[] { "TenantId", "Code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_TenantPlanId",
                schema: "entitlements",
                table: "TenantPlanPromotions",
                column: "TenantPlanId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_FallbackPlanId",
                schema: "entitlements",
                table: "TenantPlans",
                column: "FallbackPlanId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_IsActive",
                schema: "entitlements",
                table: "TenantPlans",
                column: "IsActive"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_IsDeleted",
                schema: "entitlements",
                table: "TenantPlans",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_IsPublic",
                schema: "entitlements",
                table: "TenantPlans",
                column: "IsPublic"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_Status",
                schema: "entitlements",
                table: "TenantPlans",
                column: "Status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_TenantId",
                schema: "entitlements",
                table: "TenantPlans",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_TenantId_Name",
                schema: "entitlements",
                table: "TenantPlans",
                columns: new[] { "TenantId", "Name" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_TenantId_SortOrder",
                schema: "entitlements",
                table: "TenantPlans",
                columns: new[] { "TenantId", "SortOrder" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_IsDeleted",
                schema: "entitlements",
                table: "TenantPlanVersions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_Status",
                schema: "entitlements",
                table: "TenantPlanVersions",
                column: "Status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_TenantPlanId",
                schema: "entitlements",
                table: "TenantPlanVersions",
                column: "TenantPlanId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_TenantPlanId_VersionNumber",
                schema: "entitlements",
                table: "TenantPlanVersions",
                columns: new[] { "TenantPlanId", "VersionNumber" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_IsDeleted",
                schema: "entitlements",
                table: "TenantStripeAccounts",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_OnboardingStatus",
                schema: "entitlements",
                table: "TenantStripeAccounts",
                column: "OnboardingStatus"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_StripeAccountId",
                schema: "entitlements",
                table: "TenantStripeAccounts",
                column: "StripeAccountId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_TenantId",
                schema: "entitlements",
                table: "TenantStripeAccounts",
                column: "TenantId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_DowngradedFromEditionId",
                schema: "entitlements",
                table: "TenantSubscriptions",
                column: "DowngradedFromEditionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_EditionId",
                schema: "entitlements",
                table: "TenantSubscriptions",
                column: "EditionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_GatewaySubscriptionId",
                schema: "entitlements",
                table: "TenantSubscriptions",
                column: "GatewaySubscriptionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_GracePeriodEndsAt",
                schema: "entitlements",
                table: "TenantSubscriptions",
                column: "GracePeriodEndsAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_IsDeleted",
                schema: "entitlements",
                table: "TenantSubscriptions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_TenantId",
                schema: "entitlements",
                table: "TenantSubscriptions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_TenantId_Type_Status",
                schema: "entitlements",
                table: "TenantSubscriptions",
                columns: new[] { "TenantId", "Type", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_TrialEndsAt",
                schema: "entitlements",
                table: "TenantSubscriptions",
                column: "TrialEndsAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrialNotifications_IsDeleted",
                schema: "entitlements",
                table: "TrialNotifications",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrialNotifications_SubscriptionId_Stage",
                schema: "entitlements",
                table: "TrialNotifications",
                columns: new[] { "SubscriptionId", "Stage" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrialNotifications_TenantId",
                schema: "entitlements",
                table: "TrialNotifications",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrialSnapshots_SubscriptionId",
                schema: "entitlements",
                table: "TrialSnapshots",
                column: "SubscriptionId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_ExpiresAt",
                schema: "entitlements",
                table: "UserSubscriptions",
                column: "ExpiresAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_IsDeleted",
                schema: "entitlements",
                table: "UserSubscriptions",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_PromotionId",
                schema: "entitlements",
                table: "UserSubscriptions",
                column: "PromotionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_Status",
                schema: "entitlements",
                table: "UserSubscriptions",
                column: "Status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_TenantId",
                schema: "entitlements",
                table: "UserSubscriptions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_TenantPlanId",
                schema: "entitlements",
                table: "UserSubscriptions",
                column: "TenantPlanId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_TrialEndsAt",
                schema: "entitlements",
                table: "UserSubscriptions",
                column: "TrialEndsAt"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_UserId",
                schema: "entitlements",
                table: "UserSubscriptions",
                column: "UserId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_UserId_TenantId_Status",
                schema: "entitlements",
                table: "UserSubscriptions",
                columns: new[] { "UserId", "TenantId", "Status" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AnalyticsReportPreferences", schema: "entitlements");

            migrationBuilder.DropTable(name: "AnalyticsSnapshots", schema: "entitlements");

            migrationBuilder.DropTable(name: "CommissionChargeAttempts", schema: "entitlements");

            migrationBuilder.DropTable(name: "CommissionLedgerEntries", schema: "entitlements");

            migrationBuilder.DropTable(name: "ConnectPlatformSettings", schema: "entitlements");

            migrationBuilder.DropTable(name: "DunningNotifications", schema: "entitlements");

            migrationBuilder.DropTable(name: "EditionFeatures", schema: "entitlements");

            migrationBuilder.DropTable(name: "EditionVersions", schema: "entitlements");

            migrationBuilder.DropTable(name: "GatewayPriceMappings", schema: "entitlements");

            migrationBuilder.DropTable(name: "InboxMessages", schema: "entitlements");

            migrationBuilder.DropTable(name: "InvoiceLineItems", schema: "entitlements");

            migrationBuilder.DropTable(name: "LeadActivities", schema: "entitlements");

            migrationBuilder.DropTable(name: "LeadCommunicationLogs", schema: "entitlements");

            migrationBuilder.DropTable(
                name: "OnboardingAnswerOptionConditions",
                schema: "entitlements"
            );

            migrationBuilder.DropTable(name: "OperationalAlerts", schema: "entitlements");

            migrationBuilder.DropTable(name: "OutboxMessages", schema: "entitlements");

            migrationBuilder.DropTable(name: "OverrideCostAdjustments", schema: "entitlements");

            migrationBuilder.DropTable(name: "PaymentTransactions", schema: "entitlements");

            migrationBuilder.DropTable(name: "PaymobEventLogs", schema: "entitlements");

            migrationBuilder.DropTable(name: "PendingSignupSessions", schema: "entitlements");

            migrationBuilder.DropTable(name: "PlatformCommissions", schema: "entitlements");

            migrationBuilder.DropTable(name: "PromotionRedemptions", schema: "entitlements");

            migrationBuilder.DropTable(name: "QuotaCounters", schema: "entitlements");

            migrationBuilder.DropTable(name: "RecommendationRules", schema: "entitlements");

            migrationBuilder.DropTable(name: "RecurringBillingAttempts", schema: "entitlements");

            migrationBuilder.DropTable(name: "SignupContentSettings", schema: "entitlements");

            migrationBuilder.DropTable(name: "SignupCustomerLogos", schema: "entitlements");

            migrationBuilder.DropTable(name: "SignupSessionAnswers", schema: "entitlements");

            migrationBuilder.DropTable(name: "SignupTrustMarks", schema: "entitlements");

            migrationBuilder.DropTable(name: "SignupWelcomeContents", schema: "entitlements");

            migrationBuilder.DropTable(name: "StripeEventLogs", schema: "entitlements");

            migrationBuilder.DropTable(name: "TenantPaymentGateways", schema: "entitlements");

            migrationBuilder.DropTable(name: "TenantPlanFeatures", schema: "entitlements");

            migrationBuilder.DropTable(name: "TenantPlanPrices", schema: "entitlements");

            migrationBuilder.DropTable(name: "TenantPlanVersions", schema: "entitlements");

            migrationBuilder.DropTable(name: "TrialNotifications", schema: "entitlements");

            migrationBuilder.DropTable(name: "TrialSnapshots", schema: "entitlements");

            migrationBuilder.DropTable(name: "CommissionInvoices", schema: "entitlements");

            migrationBuilder.DropTable(name: "EditionPrices", schema: "entitlements");

            migrationBuilder.DropTable(name: "PlatformLeads", schema: "entitlements");

            migrationBuilder.DropTable(name: "OnboardingAnswerOptions", schema: "entitlements");

            migrationBuilder.DropTable(name: "TenantFeatureOverrides", schema: "entitlements");

            migrationBuilder.DropTable(name: "Invoices", schema: "entitlements");

            migrationBuilder.DropTable(name: "TenantStripeAccounts", schema: "entitlements");

            migrationBuilder.DropTable(name: "UserSubscriptions", schema: "entitlements");

            migrationBuilder.DropTable(name: "EditionPromotions", schema: "entitlements");

            migrationBuilder.DropTable(name: "TenantFeatureDefinitions", schema: "entitlements");

            migrationBuilder.DropTable(name: "OnboardingQuestions", schema: "entitlements");

            migrationBuilder.DropTable(name: "Features", schema: "entitlements");

            migrationBuilder.DropTable(name: "TenantSubscriptions", schema: "entitlements");

            migrationBuilder.DropTable(name: "TenantPlanPromotions", schema: "entitlements");

            migrationBuilder.DropTable(name: "Editions", schema: "entitlements");

            migrationBuilder.DropTable(name: "TenantPlans", schema: "entitlements");

            migrationBuilder.DropTable(name: "EditionCategories", schema: "entitlements");
        }
    }
}
