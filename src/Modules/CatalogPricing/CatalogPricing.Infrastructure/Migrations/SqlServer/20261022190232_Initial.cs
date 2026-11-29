using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "catalogpricing");

            migrationBuilder.CreateTable(
                name: "CatalogItems",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Code = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    Category = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_CatalogItems", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "InboxMessages",
                schema: "catalogpricing",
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
                schema: "catalogpricing",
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
                name: "PriceBooks",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Code = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    DefaultCurrencyCode = table.Column<string>(
                        type: "nchar(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_PriceBooks", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "TaxCategories",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Code = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    RatePercentage = table.Column<decimal>(
                        type: "decimal(9,6)",
                        precision: 9,
                        scale: 6,
                        nullable: false
                    ),
                    IsInclusive = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_TaxCategories", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "PriceBookVersions",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PriceBookId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    EffectiveFromUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EffectiveToUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConfigurationIdempotencyKey = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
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
                    table.PrimaryKey("PK_PriceBookVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceBookVersions_PriceBooks_PriceBookId",
                        column: x => x.PriceBookId,
                        principalSchema: "catalogpricing",
                        principalTable: "PriceBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Offerings",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CatalogItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RetiredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DefaultCurrencyCode = table.Column<string>(
                        type: "nchar(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    TaxCategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PricingUnit = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_Offerings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Offerings_CatalogItems_CatalogItemId",
                        column: x => x.CatalogItemId,
                        principalSchema: "catalogpricing",
                        principalTable: "CatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_Offerings_TaxCategories_TaxCategoryId",
                        column: x => x.TaxCategoryId,
                        principalSchema: "catalogpricing",
                        principalTable: "TaxCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CustomerAgreementRates",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AgreementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UnitPrice = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CurrencyCode = table.Column<string>(
                        type: "nchar(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    EffectiveFromUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EffectiveToUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_CustomerAgreementRates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerAgreementRates_Offerings_OfferingId",
                        column: x => x.OfferingId,
                        principalSchema: "catalogpricing",
                        principalTable: "Offerings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "DiscountRules",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    StackingPolicy = table.Column<int>(type: "int", nullable: false),
                    CalculationType = table.Column<int>(type: "int", nullable: false),
                    Value = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CurrencyCode = table.Column<string>(
                        type: "nchar(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: true
                    ),
                    ConditionJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EffectiveFromUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EffectiveToUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_DiscountRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscountRules_Offerings_OfferingId",
                        column: x => x.OfferingId,
                        principalSchema: "catalogpricing",
                        principalTable: "Offerings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PriceEntries",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PriceBookVersionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    OfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    UnitPrice = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CurrencyCode = table.Column<string>(
                        type: "nchar(3)",
                        fixedLength: true,
                        maxLength: 3,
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
                    table.PrimaryKey("PK_PriceEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceEntries_Offerings_OfferingId",
                        column: x => x.OfferingId,
                        principalSchema: "catalogpricing",
                        principalTable: "Offerings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_PriceEntries_PriceBookVersions_PriceBookVersionId",
                        column: x => x.PriceBookVersionId,
                        principalSchema: "catalogpricing",
                        principalTable: "PriceBookVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PriceQuotes",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    QuoteNumber = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    CalculationIdempotencyKey = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    OfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchedulableResourceId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    PartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    RequestedStartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RequestedEndUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CurrencyCode = table.Column<string>(
                        type: "nchar(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    SubtotalAmount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    DiscountAmount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    TaxAmount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    RoundingAdjustment = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    GrandTotal = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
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
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceQuotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceQuotes_Offerings_OfferingId",
                        column: x => x.OfferingId,
                        principalSchema: "catalogpricing",
                        principalTable: "Offerings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PricingRules",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    ConditionJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CalculationType = table.Column<int>(type: "int", nullable: false),
                    StackingPolicy = table.Column<int>(type: "int", nullable: false),
                    UnitPrice = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CurrencyCode = table.Column<string>(
                        type: "nchar(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    EffectiveFromUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EffectiveToUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_PricingRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PricingRules_Offerings_OfferingId",
                        column: x => x.OfferingId,
                        principalSchema: "catalogpricing",
                        principalTable: "Offerings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ResourceRentalOfferings",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PriceBookId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MinDurationMinutes = table.Column<int>(type: "int", nullable: true),
                    MaxDurationMinutes = table.Column<int>(type: "int", nullable: true),
                    IncrementMinutes = table.Column<int>(type: "int", nullable: true),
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
                    table.PrimaryKey("PK_ResourceRentalOfferings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ResourceRentalOfferings_Offerings_OfferingId",
                        column: x => x.OfferingId,
                        principalSchema: "catalogpricing",
                        principalTable: "Offerings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_ResourceRentalOfferings_PriceBooks_PriceBookId",
                        column: x => x.PriceBookId,
                        principalSchema: "catalogpricing",
                        principalTable: "PriceBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PriceQuoteLines",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PriceQuoteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    LineType = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_PriceQuoteLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceQuoteLines_PriceQuotes_PriceQuoteId",
                        column: x => x.PriceQuoteId,
                        principalSchema: "catalogpricing",
                        principalTable: "PriceQuotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PriceQuoteOverrides",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PriceQuoteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalGrandTotal = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    AdjustmentAmount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    OverriddenGrandTotal = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    Reason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppliedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IdempotencyKey = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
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
                    table.PrimaryKey("PK_PriceQuoteOverrides", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceQuoteOverrides_PriceQuotes_PriceQuoteId",
                        column: x => x.PriceQuoteId,
                        principalSchema: "catalogpricing",
                        principalTable: "PriceQuotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PriceSnapshots",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PriceQuoteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PayerPartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    RequestedStartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RequestedEndUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CurrencyCode = table.Column<string>(
                        type: "nchar(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    SubtotalAmount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    DiscountAmount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    TaxAmount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    RoundingAdjustment = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    GrandTotal = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CaptureIdempotencyKey = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CapturedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    BoundAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    BoundByActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_PriceSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceSnapshots_PriceQuotes_PriceQuoteId",
                        column: x => x.PriceQuoteId,
                        principalSchema: "catalogpricing",
                        principalTable: "PriceQuotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PriceSnapshotLines",
                schema: "catalogpricing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PriceSnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    LineType = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_PriceSnapshotLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceSnapshotLines_PriceSnapshots_PriceSnapshotId",
                        column: x => x.PriceSnapshotId,
                        principalSchema: "catalogpricing",
                        principalTable: "PriceSnapshots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CatalogItems_TenantId",
                schema: "catalogpricing",
                table: "CatalogItems",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CatalogItems_TenantId_Code",
                schema: "catalogpricing",
                table: "CatalogItems",
                columns: new[] { "TenantId", "Code" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CatalogItems_TenantId_Status",
                schema: "catalogpricing",
                table: "CatalogItems",
                columns: new[] { "TenantId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAgreementRates_AgreementId",
                schema: "catalogpricing",
                table: "CustomerAgreementRates",
                column: "AgreementId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAgreementRates_EffectiveFromUtc_EffectiveToUtc",
                schema: "catalogpricing",
                table: "CustomerAgreementRates",
                columns: new[] { "EffectiveFromUtc", "EffectiveToUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAgreementRates_OfferingId",
                schema: "catalogpricing",
                table: "CustomerAgreementRates",
                column: "OfferingId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAgreementRates_TenantId",
                schema: "catalogpricing",
                table: "CustomerAgreementRates",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAgreementRates_TenantId_PartyId_OfferingId",
                schema: "catalogpricing",
                table: "CustomerAgreementRates",
                columns: new[] { "TenantId", "PartyId", "OfferingId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRules_EffectiveFromUtc_EffectiveToUtc",
                schema: "catalogpricing",
                table: "DiscountRules",
                columns: new[] { "EffectiveFromUtc", "EffectiveToUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRules_OfferingId",
                schema: "catalogpricing",
                table: "DiscountRules",
                column: "OfferingId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRules_TenantId",
                schema: "catalogpricing",
                table: "DiscountRules",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRules_TenantId_OfferingId_Priority",
                schema: "catalogpricing",
                table: "DiscountRules",
                columns: new[] { "TenantId", "OfferingId", "Priority" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_catalogpricing_InboxMessages_ProcessedOn",
                schema: "catalogpricing",
                table: "InboxMessages",
                column: "ProcessedOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_CatalogItemId",
                schema: "catalogpricing",
                table: "Offerings",
                column: "CatalogItemId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TaxCategoryId",
                schema: "catalogpricing",
                table: "Offerings",
                column: "TaxCategoryId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TenantId",
                schema: "catalogpricing",
                table: "Offerings",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TenantId_CatalogItemId",
                schema: "catalogpricing",
                table: "Offerings",
                columns: new[] { "TenantId", "CatalogItemId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TenantId_Status",
                schema: "catalogpricing",
                table: "Offerings",
                columns: new[] { "TenantId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TenantId_TaxCategoryId",
                schema: "catalogpricing",
                table: "Offerings",
                columns: new[] { "TenantId", "TaxCategoryId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_catalogpricing_OutboxMessages_ProcessedOn",
                schema: "catalogpricing",
                table: "OutboxMessages",
                column: "ProcessedOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceBooks_TenantId",
                schema: "catalogpricing",
                table: "PriceBooks",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceBooks_TenantId_Code",
                schema: "catalogpricing",
                table: "PriceBooks",
                columns: new[] { "TenantId", "Code" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceBooks_TenantId_Status",
                schema: "catalogpricing",
                table: "PriceBooks",
                columns: new[] { "TenantId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceBookVersions_PriceBookId_Status_EffectiveFromUtc_EffectiveToUtc",
                schema: "catalogpricing",
                table: "PriceBookVersions",
                columns: new[] { "PriceBookId", "Status", "EffectiveFromUtc", "EffectiveToUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceBookVersions_TenantId",
                schema: "catalogpricing",
                table: "PriceBookVersions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceBookVersions_TenantId_ConfigurationIdempotencyKey",
                schema: "catalogpricing",
                table: "PriceBookVersions",
                columns: new[] { "TenantId", "ConfigurationIdempotencyKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL AND [ConfigurationIdempotencyKey] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceBookVersions_TenantId_PriceBookId_VersionNumber",
                schema: "catalogpricing",
                table: "PriceBookVersions",
                columns: new[] { "TenantId", "PriceBookId", "VersionNumber" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceEntries_OfferingId",
                schema: "catalogpricing",
                table: "PriceEntries",
                column: "OfferingId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceEntries_PriceBookVersionId",
                schema: "catalogpricing",
                table: "PriceEntries",
                column: "PriceBookVersionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceEntries_TenantId",
                schema: "catalogpricing",
                table: "PriceEntries",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceEntries_TenantId_PriceBookVersionId_OfferingId",
                schema: "catalogpricing",
                table: "PriceEntries",
                columns: new[] { "TenantId", "PriceBookVersionId", "OfferingId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuoteLines_PriceQuoteId_SortOrder",
                schema: "catalogpricing",
                table: "PriceQuoteLines",
                columns: new[] { "PriceQuoteId", "SortOrder" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuoteLines_TenantId",
                schema: "catalogpricing",
                table: "PriceQuoteLines",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuoteOverrides_PriceQuoteId",
                schema: "catalogpricing",
                table: "PriceQuoteOverrides",
                column: "PriceQuoteId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuoteOverrides_TenantId",
                schema: "catalogpricing",
                table: "PriceQuoteOverrides",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuoteOverrides_TenantId_IdempotencyKey",
                schema: "catalogpricing",
                table: "PriceQuoteOverrides",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuoteOverrides_TenantId_PriceQuoteId",
                schema: "catalogpricing",
                table: "PriceQuoteOverrides",
                columns: new[] { "TenantId", "PriceQuoteId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuotes_ExpiresAtUtc_Status",
                schema: "catalogpricing",
                table: "PriceQuotes",
                columns: new[] { "ExpiresAtUtc", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuotes_OfferingId",
                schema: "catalogpricing",
                table: "PriceQuotes",
                column: "OfferingId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuotes_TenantId",
                schema: "catalogpricing",
                table: "PriceQuotes",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuotes_TenantId_CalculationIdempotencyKey",
                schema: "catalogpricing",
                table: "PriceQuotes",
                columns: new[] { "TenantId", "CalculationIdempotencyKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL AND [CalculationIdempotencyKey] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuotes_TenantId_PartyId",
                schema: "catalogpricing",
                table: "PriceQuotes",
                columns: new[] { "TenantId", "PartyId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuotes_TenantId_QuoteNumber",
                schema: "catalogpricing",
                table: "PriceQuotes",
                columns: new[] { "TenantId", "QuoteNumber" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuotes_TenantId_SchedulableResourceId",
                schema: "catalogpricing",
                table: "PriceQuotes",
                columns: new[] { "TenantId", "SchedulableResourceId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceSnapshotLines_PriceSnapshotId_SortOrder",
                schema: "catalogpricing",
                table: "PriceSnapshotLines",
                columns: new[] { "PriceSnapshotId", "SortOrder" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceSnapshotLines_TenantId",
                schema: "catalogpricing",
                table: "PriceSnapshotLines",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceSnapshots_PriceQuoteId",
                schema: "catalogpricing",
                table: "PriceSnapshots",
                column: "PriceQuoteId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceSnapshots_TenantId",
                schema: "catalogpricing",
                table: "PriceSnapshots",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceSnapshots_TenantId_CaptureIdempotencyKey",
                schema: "catalogpricing",
                table: "PriceSnapshots",
                columns: new[] { "TenantId", "CaptureIdempotencyKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceSnapshots_TenantId_ReservationId_Status",
                schema: "catalogpricing",
                table: "PriceSnapshots",
                columns: new[] { "TenantId", "ReservationId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceSnapshots_TenantId_ResourceId",
                schema: "catalogpricing",
                table: "PriceSnapshots",
                columns: new[] { "TenantId", "ResourceId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PricingRules_EffectiveFromUtc_EffectiveToUtc",
                schema: "catalogpricing",
                table: "PricingRules",
                columns: new[] { "EffectiveFromUtc", "EffectiveToUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PricingRules_OfferingId",
                schema: "catalogpricing",
                table: "PricingRules",
                column: "OfferingId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PricingRules_TenantId",
                schema: "catalogpricing",
                table: "PricingRules",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PricingRules_TenantId_OfferingId_Priority",
                schema: "catalogpricing",
                table: "PricingRules",
                columns: new[] { "TenantId", "OfferingId", "Priority" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ResourceRentalOfferings_OfferingId",
                schema: "catalogpricing",
                table: "ResourceRentalOfferings",
                column: "OfferingId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ResourceRentalOfferings_PriceBookId",
                schema: "catalogpricing",
                table: "ResourceRentalOfferings",
                column: "PriceBookId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ResourceRentalOfferings_ResourceId",
                schema: "catalogpricing",
                table: "ResourceRentalOfferings",
                column: "ResourceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ResourceRentalOfferings_TenantId",
                schema: "catalogpricing",
                table: "ResourceRentalOfferings",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ResourceRentalOfferings_TenantId_OfferingId",
                schema: "catalogpricing",
                table: "ResourceRentalOfferings",
                columns: new[] { "TenantId", "OfferingId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ResourceRentalOfferings_TenantId_PriceBookId",
                schema: "catalogpricing",
                table: "ResourceRentalOfferings",
                columns: new[] { "TenantId", "PriceBookId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TaxCategories_TenantId",
                schema: "catalogpricing",
                table: "TaxCategories",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TaxCategories_TenantId_Code",
                schema: "catalogpricing",
                table: "TaxCategories",
                columns: new[] { "TenantId", "Code" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CustomerAgreementRates", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "DiscountRules", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "InboxMessages", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "OutboxMessages", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "PriceEntries", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "PriceQuoteLines", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "PriceQuoteOverrides", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "PriceSnapshotLines", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "PricingRules", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "ResourceRentalOfferings", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "PriceBookVersions", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "PriceSnapshots", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "PriceBooks", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "PriceQuotes", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "Offerings", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "CatalogItems", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "TaxCategories", schema: "catalogpricing");
        }
    }
}
