using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Phase05_Sprint01_CompensationBaseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "compensation_records",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    wage_basis = table.Column<int>(type: "integer", nullable: false),
                    base_rate = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    currency = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    effective_from = table.Column<DateOnly>(type: "date", nullable: false),
                    effective_to = table.Column<DateOnly>(type: "date", nullable: true),
                    source_contract_id = table.Column<Guid>(type: "uuid", nullable: true),
                    change_reason = table.Column<string>(
                        type: "character varying(250)",
                        maxLength: 250,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_compensation_records", x => x.id);
                    table.ForeignKey(
                        name: "FK_compensation_records_employment_contracts_source_contract_id",
                        column: x => x.source_contract_id,
                        principalSchema: "hrms",
                        principalTable: "employment_contracts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_compensation_records_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_compensation_records_source_contract_id",
                schema: "hrms",
                table: "compensation_records",
                column: "source_contract_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_compensation_records_staff_member_id",
                schema: "hrms",
                table: "compensation_records",
                column: "staff_member_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_compensation_records_tenant_id",
                schema: "hrms",
                table: "compensation_records",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_compensation_records_tenant_id_staff_member_id_effective_fr~",
                schema: "hrms",
                table: "compensation_records",
                columns: new[] { "tenant_id", "staff_member_id", "effective_from" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_compensation_records_tenant_id_staff_member_id_is_active",
                schema: "hrms",
                table: "compensation_records",
                columns: new[] { "tenant_id", "staff_member_id", "is_active" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "compensation_records", schema: "hrms");
        }
    }
}
