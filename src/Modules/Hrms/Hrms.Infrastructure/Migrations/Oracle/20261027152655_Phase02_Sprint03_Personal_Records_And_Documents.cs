using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Phase02_Sprint03_Personal_Records_And_Documents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "STAFF_DOCUMENTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DOCUMENT_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TITLE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DOCUMENT_MEDIA_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    FILE_NAME = table.Column<string>(
                        type: "VARCHAR2(260)",
                        maxLength: 260,
                        nullable: false
                    ),
                    FILE_SIZE = table.Column<long>(type: "NUMBER(19)", nullable: true),
                    MIME_TYPE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ISSUE_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPIRY_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_CONFIDENTIAL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_STAFF_DOCUMENTS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "STAFF_PERSONAL_RECORDS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATE_OF_BIRTH = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    GENDER = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    NATIONALITY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    MARITAL_STATUS = table.Column<string>(
                        type: "VARCHAR2(30)",
                        maxLength: 30,
                        nullable: true
                    ),
                    MILITARY_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    NATIONAL_ID = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    SOCIAL_INSURANCE_NUMBER = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    TAX_ID = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    EMERGENCY_CONTACT_NAME = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    EMERGENCY_CONTACT_RELATIONSHIP = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    EMERGENCY_CONTACT_PHONE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    DEPENDENTS_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    BANK_NAME = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    BANK_ACCOUNT_NUMBER = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    IBAN = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    SWIFT_CODE = table.Column<string>(
                        type: "VARCHAR2(30)",
                        maxLength: 30,
                        nullable: true
                    ),
                    MEDICAL_FITNESS_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MEDICAL_CERTIFICATE_EXPIRY_DATE = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    MEDICAL_RESTRICTIONS = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_STAFF_PERSONAL_RECORDS", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_DOCUMENTS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "STAFF_DOCUMENTS",
                column: "STAFF_MEMBER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_DOCUMENTS_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_DOCUMENTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_DOCUMENTS_TENANT_ID_EXPIRY_DATE",
                schema: "HRMS",
                table: "STAFF_DOCUMENTS",
                columns: new[] { "TENANT_ID", "EXPIRY_DATE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_DOCUMENTS_TENANT_ID_STAFF_MEMBER_ID_DOCUMENT_TYPE",
                schema: "HRMS",
                table: "STAFF_DOCUMENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "DOCUMENT_TYPE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_PERSONAL_RECORDS_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_PERSONAL_RECORDS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_PERSONAL_RECORDS_TENANT_ID_NATIONAL_ID",
                schema: "HRMS",
                table: "STAFF_PERSONAL_RECORDS",
                columns: new[] { "TENANT_ID", "NATIONAL_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_PERSONAL_RECORDS_TENANT_ID_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "STAFF_PERSONAL_RECORDS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "STAFF_DOCUMENTS", schema: "HRMS");

            migrationBuilder.DropTable(name: "STAFF_PERSONAL_RECORDS", schema: "HRMS");
        }
    }
}
