using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Phase05_Sprint01_CompensationBaseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "COMPENSATION_RECORDS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    WAGE_BASIS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    BASE_RATE = table.Column<decimal>(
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
                    SOURCE_CONTRACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CHANGE_REASON = table.Column<string>(
                        type: "VARCHAR2(250)",
                        maxLength: 250,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMPENSATION_RECORDS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_COMPENSATION_RECORDS_EMPLOYMENT_CONTRACTS_SOURCE_CONTRACT_ID",
                        column: x => x.SOURCE_CONTRACT_ID,
                        principalSchema: "HRMS",
                        principalTable: "EMPLOYMENT_CONTRACTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_COMPENSATION_RECORDS_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_RECORDS_SOURCE_CONTRACT_ID",
                schema: "HRMS",
                table: "COMPENSATION_RECORDS",
                column: "SOURCE_CONTRACT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_RECORDS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "COMPENSATION_RECORDS",
                column: "STAFF_MEMBER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_RECORDS_TENANT_ID",
                schema: "HRMS",
                table: "COMPENSATION_RECORDS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_RECORDS_TENANT_ID_STAFF_MEMBER_ID_EFFECTIVE_FROM",
                schema: "HRMS",
                table: "COMPENSATION_RECORDS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "EFFECTIVE_FROM" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_RECORDS_TENANT_ID_STAFF_MEMBER_ID_IS_ACTIVE",
                schema: "HRMS",
                table: "COMPENSATION_RECORDS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "IS_ACTIVE" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "COMPENSATION_RECORDS", schema: "HRMS");
        }
    }
}
