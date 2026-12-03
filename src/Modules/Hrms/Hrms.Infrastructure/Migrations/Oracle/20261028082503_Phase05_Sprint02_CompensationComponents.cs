using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Phase05_Sprint02_CompensationComponents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "COMPENSATION_COMPONENTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CATEGORY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FREQUENCY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TITLE = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    CURRENCY = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    EFFECTIVE_FROM = table.Column<DateTime>(type: "DATE", nullable: false),
                    EFFECTIVE_TO = table.Column<DateTime>(type: "DATE", nullable: true),
                    IS_TAXABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_SUBJECT_TO_SOCIAL_INSURANCE = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CANCELLATION_REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CANCELLED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CANCELLED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMPENSATION_COMPONENTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_COMPENSATION_COMPONENTS_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_COMPONENTS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "COMPENSATION_COMPONENTS",
                column: "STAFF_MEMBER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_COMPONENTS_TENANT_ID",
                schema: "HRMS",
                table: "COMPENSATION_COMPONENTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_COMPONENTS_TENANT_ID_STAFF_MEMBER_ID_CATEGORY",
                schema: "HRMS",
                table: "COMPENSATION_COMPONENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "CATEGORY" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_COMPONENTS_TENANT_ID_STAFF_MEMBER_ID_EFFECTIVE_FROM",
                schema: "HRMS",
                table: "COMPENSATION_COMPONENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "EFFECTIVE_FROM" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_COMPONENTS_TENANT_ID_STAFF_MEMBER_ID_STATUS",
                schema: "HRMS",
                table: "COMPENSATION_COMPONENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "STATUS" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "COMPENSATION_COMPONENTS", schema: "HRMS");
        }
    }
}
