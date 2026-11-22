using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "finance");

            migrationBuilder.CreateTable(
                name: "CustomerInvoices",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InvoiceNumber = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CustomerPartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PayerPartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PriceSnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SchedulableResourceId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    FacilityResourceProfileId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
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
                    TotalAmount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    AdjustmentAmount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false,
                        defaultValue: 0m
                    ),
                    PaidAmount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    Version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    IssuedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DueAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Source = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SourceReference = table.Column<string>(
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
                    table.PrimaryKey("PK_CustomerInvoices", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "InboxMessages",
                schema: "finance",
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
                schema: "finance",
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
                name: "RecordedPayments",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PaymentNumber = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Method = table.Column<int>(type: "int", nullable: false),
                    CurrencyCode = table.Column<string>(
                        type: "nchar(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    Amount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    AllocatedAmount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    Version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    PayerPartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SchedulableResourceId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    FacilityResourceProfileId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    RecordedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RecordedByActorId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    IdempotencyKey = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    ExternalReference = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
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
                    table.PrimaryKey("PK_RecordedPayments", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "CustomerInvoiceAdjustments",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CustomerInvoiceId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    PreviousPriceSnapshotId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    ReplacementPriceSnapshotId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    Amount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    TransitionCode = table.Column<string>(
                        type: "nvarchar(16)",
                        maxLength: 16,
                        nullable: false
                    ),
                    AdjustedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AdjustedByActorId = table.Column<Guid>(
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
                    table.PrimaryKey("PK_CustomerInvoiceAdjustments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerInvoiceAdjustments_CustomerInvoices_CustomerInvoiceId",
                        column: x => x.CustomerInvoiceId,
                        principalSchema: "finance",
                        principalTable: "CustomerInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CustomerInvoiceLines",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    LineType = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    UnitAmount = table.Column<decimal>(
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
                    TotalAmount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    PriceSnapshotLineId = table.Column<Guid>(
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
                    table.PrimaryKey("PK_CustomerInvoiceLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerInvoiceLines_CustomerInvoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "finance",
                        principalTable: "CustomerInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PaymentAllocations",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    AllocatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_PaymentAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentAllocations_CustomerInvoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "finance",
                        principalTable: "CustomerInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_PaymentAllocations_RecordedPayments_PaymentId",
                        column: x => x.PaymentId,
                        principalSchema: "finance",
                        principalTable: "RecordedPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PaymentReceipts",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RecordedPaymentId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    ReceiptNumber = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    IdempotencyKey = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    IssuedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IssuedByActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AcknowledgementNotes = table.Column<string>(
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
                    table.PrimaryKey("PK_PaymentReceipts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentReceipts_RecordedPayments_RecordedPaymentId",
                        column: x => x.RecordedPaymentId,
                        principalSchema: "finance",
                        principalTable: "RecordedPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PaymentRefunds",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RecordedPaymentId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    CustomerInvoiceId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    CurrencyCode = table.Column<string>(
                        type: "nchar(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    Amount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    IdempotencyKey = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    Reason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    RefundedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RefundedByActorId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    ExternalReference = table.Column<string>(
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
                    table.PrimaryKey("PK_PaymentRefunds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentRefunds_CustomerInvoices_CustomerInvoiceId",
                        column: x => x.CustomerInvoiceId,
                        principalSchema: "finance",
                        principalTable: "CustomerInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_PaymentRefunds_RecordedPayments_RecordedPaymentId",
                        column: x => x.RecordedPaymentId,
                        principalSchema: "finance",
                        principalTable: "RecordedPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceAdjustments_CustomerInvoiceId",
                schema: "finance",
                table: "CustomerInvoiceAdjustments",
                column: "CustomerInvoiceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceAdjustments_TenantId_CustomerInvoiceId_AdjustedAtUtc",
                schema: "finance",
                table: "CustomerInvoiceAdjustments",
                columns: new[] { "TenantId", "CustomerInvoiceId", "AdjustedAtUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceAdjustments_TenantId_ReplacementPriceSnapshotId",
                schema: "finance",
                table: "CustomerInvoiceAdjustments",
                columns: new[] { "TenantId", "ReplacementPriceSnapshotId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceLines_InvoiceId",
                schema: "finance",
                table: "CustomerInvoiceLines",
                column: "InvoiceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceLines_TenantId",
                schema: "finance",
                table: "CustomerInvoiceLines",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceLines_TenantId_InvoiceId_SortOrder",
                schema: "finance",
                table: "CustomerInvoiceLines",
                columns: new[] { "TenantId", "InvoiceId", "SortOrder" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceLines_TenantId_PriceSnapshotLineId",
                schema: "finance",
                table: "CustomerInvoiceLines",
                columns: new[] { "TenantId", "PriceSnapshotLineId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId",
                schema: "finance",
                table: "CustomerInvoices",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId_CustomerPartyId",
                schema: "finance",
                table: "CustomerInvoices",
                columns: new[] { "TenantId", "CustomerPartyId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId_InvoiceNumber",
                schema: "finance",
                table: "CustomerInvoices",
                columns: new[] { "TenantId", "InvoiceNumber" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId_PayerPartyId",
                schema: "finance",
                table: "CustomerInvoices",
                columns: new[] { "TenantId", "PayerPartyId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId_PriceSnapshotId",
                schema: "finance",
                table: "CustomerInvoices",
                columns: new[] { "TenantId", "PriceSnapshotId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId_ReservationId",
                schema: "finance",
                table: "CustomerInvoices",
                columns: new[] { "TenantId", "ReservationId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL AND [ReservationId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId_SchedulableResourceId",
                schema: "finance",
                table: "CustomerInvoices",
                columns: new[] { "TenantId", "SchedulableResourceId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_finance_InboxMessages_ProcessedOn",
                schema: "finance",
                table: "InboxMessages",
                column: "ProcessedOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_finance_OutboxMessages_ProcessedOn",
                schema: "finance",
                table: "OutboxMessages",
                column: "ProcessedOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_InvoiceId",
                schema: "finance",
                table: "PaymentAllocations",
                column: "InvoiceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_PaymentId",
                schema: "finance",
                table: "PaymentAllocations",
                column: "PaymentId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_TenantId",
                schema: "finance",
                table: "PaymentAllocations",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_TenantId_IdempotencyKey",
                schema: "finance",
                table: "PaymentAllocations",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_TenantId_InvoiceId",
                schema: "finance",
                table: "PaymentAllocations",
                columns: new[] { "TenantId", "InvoiceId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_TenantId_PaymentId",
                schema: "finance",
                table: "PaymentAllocations",
                columns: new[] { "TenantId", "PaymentId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReceipts_RecordedPaymentId",
                schema: "finance",
                table: "PaymentReceipts",
                column: "RecordedPaymentId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReceipts_TenantId_IdempotencyKey",
                schema: "finance",
                table: "PaymentReceipts",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReceipts_TenantId_ReceiptNumber",
                schema: "finance",
                table: "PaymentReceipts",
                columns: new[] { "TenantId", "ReceiptNumber" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReceipts_TenantId_RecordedPaymentId",
                schema: "finance",
                table: "PaymentReceipts",
                columns: new[] { "TenantId", "RecordedPaymentId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRefunds_CustomerInvoiceId",
                schema: "finance",
                table: "PaymentRefunds",
                column: "CustomerInvoiceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRefunds_RecordedPaymentId",
                schema: "finance",
                table: "PaymentRefunds",
                column: "RecordedPaymentId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRefunds_TenantId_IdempotencyKey",
                schema: "finance",
                table: "PaymentRefunds",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRefunds_TenantId_RecordedPaymentId_CustomerInvoiceId",
                schema: "finance",
                table: "PaymentRefunds",
                columns: new[] { "TenantId", "RecordedPaymentId", "CustomerInvoiceId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecordedPayments_TenantId",
                schema: "finance",
                table: "RecordedPayments",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecordedPayments_TenantId_IdempotencyKey",
                schema: "finance",
                table: "RecordedPayments",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecordedPayments_TenantId_PayerPartyId",
                schema: "finance",
                table: "RecordedPayments",
                columns: new[] { "TenantId", "PayerPartyId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecordedPayments_TenantId_PaymentNumber",
                schema: "finance",
                table: "RecordedPayments",
                columns: new[] { "TenantId", "PaymentNumber" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecordedPayments_TenantId_ReservationId",
                schema: "finance",
                table: "RecordedPayments",
                columns: new[] { "TenantId", "ReservationId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecordedPayments_TenantId_SchedulableResourceId",
                schema: "finance",
                table: "RecordedPayments",
                columns: new[] { "TenantId", "SchedulableResourceId" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CustomerInvoiceAdjustments", schema: "finance");

            migrationBuilder.DropTable(name: "CustomerInvoiceLines", schema: "finance");

            migrationBuilder.DropTable(name: "InboxMessages", schema: "finance");

            migrationBuilder.DropTable(name: "OutboxMessages", schema: "finance");

            migrationBuilder.DropTable(name: "PaymentAllocations", schema: "finance");

            migrationBuilder.DropTable(name: "PaymentReceipts", schema: "finance");

            migrationBuilder.DropTable(name: "PaymentRefunds", schema: "finance");

            migrationBuilder.DropTable(name: "CustomerInvoices", schema: "finance");

            migrationBuilder.DropTable(name: "RecordedPayments", schema: "finance");
        }
    }
}
