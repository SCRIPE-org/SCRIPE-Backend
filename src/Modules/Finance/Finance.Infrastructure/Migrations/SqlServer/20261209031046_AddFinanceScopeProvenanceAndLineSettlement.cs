using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddFinanceScopeProvenanceAndLineSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "finance",
                table: "RecordedPayments",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentId",
                schema: "finance",
                table: "RecordedPayments",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "ScopeLevel",
                schema: "finance",
                table: "RecordedPayments",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SiteId",
                schema: "finance",
                table: "RecordedPayments",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SourceEntityId",
                schema: "finance",
                table: "RecordedPayments",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "SourceEntityTypeKey",
                schema: "finance",
                table: "RecordedPayments",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "finance",
                table: "CustomerInvoices",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentId",
                schema: "finance",
                table: "CustomerInvoices",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "ScopeLevel",
                schema: "finance",
                table: "CustomerInvoices",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SiteId",
                schema: "finance",
                table: "CustomerInvoices",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SourceEntityId",
                schema: "finance",
                table: "CustomerInvoices",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "SourceEntityTypeKey",
                schema: "finance",
                table: "CustomerInvoices",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<decimal>(
                name: "AllocatedAmount",
                schema: "finance",
                table: "CustomerInvoiceLines",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m
            );

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "finance",
                table: "CustomerInvoiceLines",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentId",
                schema: "finance",
                table: "CustomerInvoiceLines",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "FacilityResourceProfileId",
                schema: "finance",
                table: "CustomerInvoiceLines",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<decimal>(
                name: "RefundedAmount",
                schema: "finance",
                table: "CustomerInvoiceLines",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m
            );

            migrationBuilder.AddColumn<int>(
                name: "ScopeLevel",
                schema: "finance",
                table: "CustomerInvoiceLines",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SiteId",
                schema: "finance",
                table: "CustomerInvoiceLines",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SourceEntityId",
                schema: "finance",
                table: "CustomerInvoiceLines",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "SourceEntityTypeKey",
                schema: "finance",
                table: "CustomerInvoiceLines",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "PaymentAllocationLines",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PaymentAllocationId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    CustomerInvoiceLineId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    Amount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    ScopeLevel = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FacilityResourceProfileId = table.Column<Guid>(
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
                    table.PrimaryKey("PK_PaymentAllocationLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentAllocationLines_CustomerInvoiceLines_CustomerInvoiceLineId",
                        column: x => x.CustomerInvoiceLineId,
                        principalSchema: "finance",
                        principalTable: "CustomerInvoiceLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_PaymentAllocationLines_PaymentAllocations_PaymentAllocationId",
                        column: x => x.PaymentAllocationId,
                        principalSchema: "finance",
                        principalTable: "PaymentAllocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PaymentRefundLines",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PaymentRefundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerInvoiceLineId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    Amount = table.Column<decimal>(
                        type: "decimal(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    ScopeLevel = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FacilityResourceProfileId = table.Column<Guid>(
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
                    table.PrimaryKey("PK_PaymentRefundLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentRefundLines_CustomerInvoiceLines_CustomerInvoiceLineId",
                        column: x => x.CustomerInvoiceLineId,
                        principalSchema: "finance",
                        principalTable: "CustomerInvoiceLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_PaymentRefundLines_PaymentRefunds_PaymentRefundId",
                        column: x => x.PaymentRefundId,
                        principalSchema: "finance",
                        principalTable: "PaymentRefunds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecordedPayments_TenantId_BranchId",
                schema: "finance",
                table: "RecordedPayments",
                columns: new[] { "TenantId", "BranchId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecordedPayments_TenantId_DepartmentId",
                schema: "finance",
                table: "RecordedPayments",
                columns: new[] { "TenantId", "DepartmentId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecordedPayments_TenantId_SiteId",
                schema: "finance",
                table: "RecordedPayments",
                columns: new[] { "TenantId", "SiteId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RecordedPayments_TenantId_SourceEntityTypeKey_SourceEntityId",
                schema: "finance",
                table: "RecordedPayments",
                columns: new[] { "TenantId", "SourceEntityTypeKey", "SourceEntityId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId_BranchId",
                schema: "finance",
                table: "CustomerInvoices",
                columns: new[] { "TenantId", "BranchId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId_DepartmentId",
                schema: "finance",
                table: "CustomerInvoices",
                columns: new[] { "TenantId", "DepartmentId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId_SiteId",
                schema: "finance",
                table: "CustomerInvoices",
                columns: new[] { "TenantId", "SiteId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId_SourceEntityTypeKey_SourceEntityId",
                schema: "finance",
                table: "CustomerInvoices",
                columns: new[] { "TenantId", "SourceEntityTypeKey", "SourceEntityId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceLines_TenantId_BranchId",
                schema: "finance",
                table: "CustomerInvoiceLines",
                columns: new[] { "TenantId", "BranchId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceLines_TenantId_DepartmentId",
                schema: "finance",
                table: "CustomerInvoiceLines",
                columns: new[] { "TenantId", "DepartmentId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceLines_TenantId_FacilityResourceProfileId",
                schema: "finance",
                table: "CustomerInvoiceLines",
                columns: new[] { "TenantId", "FacilityResourceProfileId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceLines_TenantId_SiteId",
                schema: "finance",
                table: "CustomerInvoiceLines",
                columns: new[] { "TenantId", "SiteId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoiceLines_TenantId_SourceEntityTypeKey_SourceEntityId",
                schema: "finance",
                table: "CustomerInvoiceLines",
                columns: new[] { "TenantId", "SourceEntityTypeKey", "SourceEntityId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocationLines_CustomerInvoiceLineId",
                schema: "finance",
                table: "PaymentAllocationLines",
                column: "CustomerInvoiceLineId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocationLines_PaymentAllocationId",
                schema: "finance",
                table: "PaymentAllocationLines",
                column: "PaymentAllocationId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocationLines_TenantId",
                schema: "finance",
                table: "PaymentAllocationLines",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocationLines_TenantId_BranchId",
                schema: "finance",
                table: "PaymentAllocationLines",
                columns: new[] { "TenantId", "BranchId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocationLines_TenantId_CustomerInvoiceLineId",
                schema: "finance",
                table: "PaymentAllocationLines",
                columns: new[] { "TenantId", "CustomerInvoiceLineId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocationLines_TenantId_FacilityResourceProfileId",
                schema: "finance",
                table: "PaymentAllocationLines",
                columns: new[] { "TenantId", "FacilityResourceProfileId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocationLines_TenantId_PaymentAllocationId_CustomerInvoiceLineId",
                schema: "finance",
                table: "PaymentAllocationLines",
                columns: new[] { "TenantId", "PaymentAllocationId", "CustomerInvoiceLineId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRefundLines_CustomerInvoiceLineId",
                schema: "finance",
                table: "PaymentRefundLines",
                column: "CustomerInvoiceLineId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRefundLines_PaymentRefundId",
                schema: "finance",
                table: "PaymentRefundLines",
                column: "PaymentRefundId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRefundLines_TenantId",
                schema: "finance",
                table: "PaymentRefundLines",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRefundLines_TenantId_BranchId",
                schema: "finance",
                table: "PaymentRefundLines",
                columns: new[] { "TenantId", "BranchId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRefundLines_TenantId_CustomerInvoiceLineId",
                schema: "finance",
                table: "PaymentRefundLines",
                columns: new[] { "TenantId", "CustomerInvoiceLineId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRefundLines_TenantId_FacilityResourceProfileId",
                schema: "finance",
                table: "PaymentRefundLines",
                columns: new[] { "TenantId", "FacilityResourceProfileId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRefundLines_TenantId_PaymentRefundId_CustomerInvoiceLineId",
                schema: "finance",
                table: "PaymentRefundLines",
                columns: new[] { "TenantId", "PaymentRefundId", "CustomerInvoiceLineId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PaymentAllocationLines", schema: "finance");

            migrationBuilder.DropTable(name: "PaymentRefundLines", schema: "finance");

            migrationBuilder.DropIndex(
                name: "IX_RecordedPayments_TenantId_BranchId",
                schema: "finance",
                table: "RecordedPayments"
            );

            migrationBuilder.DropIndex(
                name: "IX_RecordedPayments_TenantId_DepartmentId",
                schema: "finance",
                table: "RecordedPayments"
            );

            migrationBuilder.DropIndex(
                name: "IX_RecordedPayments_TenantId_SiteId",
                schema: "finance",
                table: "RecordedPayments"
            );

            migrationBuilder.DropIndex(
                name: "IX_RecordedPayments_TenantId_SourceEntityTypeKey_SourceEntityId",
                schema: "finance",
                table: "RecordedPayments"
            );

            migrationBuilder.DropIndex(
                name: "IX_CustomerInvoices_TenantId_BranchId",
                schema: "finance",
                table: "CustomerInvoices"
            );

            migrationBuilder.DropIndex(
                name: "IX_CustomerInvoices_TenantId_DepartmentId",
                schema: "finance",
                table: "CustomerInvoices"
            );

            migrationBuilder.DropIndex(
                name: "IX_CustomerInvoices_TenantId_SiteId",
                schema: "finance",
                table: "CustomerInvoices"
            );

            migrationBuilder.DropIndex(
                name: "IX_CustomerInvoices_TenantId_SourceEntityTypeKey_SourceEntityId",
                schema: "finance",
                table: "CustomerInvoices"
            );

            migrationBuilder.DropIndex(
                name: "IX_CustomerInvoiceLines_TenantId_BranchId",
                schema: "finance",
                table: "CustomerInvoiceLines"
            );

            migrationBuilder.DropIndex(
                name: "IX_CustomerInvoiceLines_TenantId_DepartmentId",
                schema: "finance",
                table: "CustomerInvoiceLines"
            );

            migrationBuilder.DropIndex(
                name: "IX_CustomerInvoiceLines_TenantId_FacilityResourceProfileId",
                schema: "finance",
                table: "CustomerInvoiceLines"
            );

            migrationBuilder.DropIndex(
                name: "IX_CustomerInvoiceLines_TenantId_SiteId",
                schema: "finance",
                table: "CustomerInvoiceLines"
            );

            migrationBuilder.DropIndex(
                name: "IX_CustomerInvoiceLines_TenantId_SourceEntityTypeKey_SourceEntityId",
                schema: "finance",
                table: "CustomerInvoiceLines"
            );

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "finance",
                table: "RecordedPayments"
            );

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                schema: "finance",
                table: "RecordedPayments"
            );

            migrationBuilder.DropColumn(
                name: "ScopeLevel",
                schema: "finance",
                table: "RecordedPayments"
            );

            migrationBuilder.DropColumn(
                name: "SiteId",
                schema: "finance",
                table: "RecordedPayments"
            );

            migrationBuilder.DropColumn(
                name: "SourceEntityId",
                schema: "finance",
                table: "RecordedPayments"
            );

            migrationBuilder.DropColumn(
                name: "SourceEntityTypeKey",
                schema: "finance",
                table: "RecordedPayments"
            );

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "finance",
                table: "CustomerInvoices"
            );

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                schema: "finance",
                table: "CustomerInvoices"
            );

            migrationBuilder.DropColumn(
                name: "ScopeLevel",
                schema: "finance",
                table: "CustomerInvoices"
            );

            migrationBuilder.DropColumn(
                name: "SiteId",
                schema: "finance",
                table: "CustomerInvoices"
            );

            migrationBuilder.DropColumn(
                name: "SourceEntityId",
                schema: "finance",
                table: "CustomerInvoices"
            );

            migrationBuilder.DropColumn(
                name: "SourceEntityTypeKey",
                schema: "finance",
                table: "CustomerInvoices"
            );

            migrationBuilder.DropColumn(
                name: "AllocatedAmount",
                schema: "finance",
                table: "CustomerInvoiceLines"
            );

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "finance",
                table: "CustomerInvoiceLines"
            );

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                schema: "finance",
                table: "CustomerInvoiceLines"
            );

            migrationBuilder.DropColumn(
                name: "FacilityResourceProfileId",
                schema: "finance",
                table: "CustomerInvoiceLines"
            );

            migrationBuilder.DropColumn(
                name: "RefundedAmount",
                schema: "finance",
                table: "CustomerInvoiceLines"
            );

            migrationBuilder.DropColumn(
                name: "ScopeLevel",
                schema: "finance",
                table: "CustomerInvoiceLines"
            );

            migrationBuilder.DropColumn(
                name: "SiteId",
                schema: "finance",
                table: "CustomerInvoiceLines"
            );

            migrationBuilder.DropColumn(
                name: "SourceEntityId",
                schema: "finance",
                table: "CustomerInvoiceLines"
            );

            migrationBuilder.DropColumn(
                name: "SourceEntityTypeKey",
                schema: "finance",
                table: "CustomerInvoiceLines"
            );
        }
    }
}
