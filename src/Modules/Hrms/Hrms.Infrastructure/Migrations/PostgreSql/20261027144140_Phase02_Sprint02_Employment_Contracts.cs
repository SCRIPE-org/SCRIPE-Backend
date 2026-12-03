using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Phase02_Sprint02_Employment_Contracts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "employment_contracts",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contract_number = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    contract_type = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    start_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    end_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    signed_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    job_title = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    job_grade_id = table.Column<Guid>(type: "uuid", nullable: true),
                    legal_employer_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    working_hours_per_week = table.Column<decimal>(
                        type: "numeric(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: true
                    ),
                    notice_period_days = table.Column<int>(type: "integer", nullable: true),
                    base_salary = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: true
                    ),
                    currency = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: true
                    ),
                    document_media_id = table.Column<Guid>(type: "uuid", nullable: true),
                    document_file_name = table.Column<string>(
                        type: "character varying(260)",
                        maxLength: 260,
                        nullable: true
                    ),
                    notes = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    previous_contract_id = table.Column<Guid>(type: "uuid", nullable: true),
                    amendment_reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_employment_contracts", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_employment_contracts_staff_member_id",
                schema: "hrms",
                table: "employment_contracts",
                column: "staff_member_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_employment_contracts_tenant_id",
                schema: "hrms",
                table: "employment_contracts",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_employment_contracts_tenant_id_contract_number",
                schema: "hrms",
                table: "employment_contracts",
                columns: new[] { "tenant_id", "contract_number" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_employment_contracts_tenant_id_end_date",
                schema: "hrms",
                table: "employment_contracts",
                columns: new[] { "tenant_id", "end_date" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_employment_contracts_tenant_id_staff_member_id_is_active",
                schema: "hrms",
                table: "employment_contracts",
                columns: new[] { "tenant_id", "staff_member_id", "is_active" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "employment_contracts", schema: "hrms");
        }
    }
}
