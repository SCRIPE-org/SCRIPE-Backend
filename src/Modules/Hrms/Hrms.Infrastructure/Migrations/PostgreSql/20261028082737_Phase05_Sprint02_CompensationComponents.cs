using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Phase05_Sprint02_CompensationComponents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "compensation_components",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<int>(type: "integer", nullable: false),
                    frequency = table.Column<int>(type: "integer", nullable: false),
                    title = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    amount = table.Column<decimal>(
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
                    is_taxable = table.Column<bool>(type: "boolean", nullable: false),
                    is_subject_to_social_insurance = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    cancellation_reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    cancelled_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    cancelled_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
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
                    table.PrimaryKey("PK_compensation_components", x => x.id);
                    table.ForeignKey(
                        name: "FK_compensation_components_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_compensation_components_staff_member_id",
                schema: "hrms",
                table: "compensation_components",
                column: "staff_member_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_compensation_components_tenant_id",
                schema: "hrms",
                table: "compensation_components",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_compensation_components_tenant_id_staff_member_id_category",
                schema: "hrms",
                table: "compensation_components",
                columns: new[] { "tenant_id", "staff_member_id", "category" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_compensation_components_tenant_id_staff_member_id_effective~",
                schema: "hrms",
                table: "compensation_components",
                columns: new[] { "tenant_id", "staff_member_id", "effective_from" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_compensation_components_tenant_id_staff_member_id_status",
                schema: "hrms",
                table: "compensation_components",
                columns: new[] { "tenant_id", "staff_member_id", "status" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "compensation_components", schema: "hrms");
        }
    }
}
