using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Phase02_Sprint02_Employment_Contracts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EMPLOYMENT_CONTRACTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CONTRACT_NUMBER = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    CONTRACT_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    START_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SIGNED_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    JOB_TITLE = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    JOB_GRADE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LEGAL_EMPLOYER_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    WORKING_HOURS_PER_WEEK = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: true
                    ),
                    NOTICE_PERIOD_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    BASE_SALARY = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: true
                    ),
                    CURRENCY = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: true
                    ),
                    DOCUMENT_MEDIA_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DOCUMENT_FILE_NAME = table.Column<string>(
                        type: "VARCHAR2(260)",
                        maxLength: 260,
                        nullable: true
                    ),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    PREVIOUS_CONTRACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    AMENDMENT_REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EMPLOYMENT_CONTRACTS", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_CONTRACTS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "EMPLOYMENT_CONTRACTS",
                column: "STAFF_MEMBER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_CONTRACTS_TENANT_ID",
                schema: "HRMS",
                table: "EMPLOYMENT_CONTRACTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_CONTRACTS_TENANT_ID_CONTRACT_NUMBER",
                schema: "HRMS",
                table: "EMPLOYMENT_CONTRACTS",
                columns: new[] { "TENANT_ID", "CONTRACT_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_CONTRACTS_TENANT_ID_END_DATE",
                schema: "HRMS",
                table: "EMPLOYMENT_CONTRACTS",
                columns: new[] { "TENANT_ID", "END_DATE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_CONTRACTS_TENANT_ID_STAFF_MEMBER_ID_IS_ACTIVE",
                schema: "HRMS",
                table: "EMPLOYMENT_CONTRACTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "IS_ACTIVE" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "EMPLOYMENT_CONTRACTS", schema: "HRMS");
        }
    }
}
