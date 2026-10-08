using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddHrmsEntities type.
    /// </summary>
    public partial class AddHrmsEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Certifications",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFFMEMBERID = table.Column<string>(type: "CLOB", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    ISSUER = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    ISSUEDON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRESON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Certifications", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "EmploymentRecords",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFFMEMBERID = table.Column<string>(type: "CLOB", nullable: false),
                    EMPLOYMENTTYPE = table.Column<string>(type: "CLOB", nullable: false),
                    STARTDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ENDDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmploymentRecords", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "Qualifications",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFFMEMBERID = table.Column<string>(type: "CLOB", nullable: false),
                    TITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    INSTITUTION = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    AWARDEDON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Qualifications", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "StaffAssignments",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFFMEMBERID = table.Column<string>(type: "CLOB", nullable: false),
                    ORGANIZATIONUNITID = table.Column<string>(type: "CLOB", nullable: false),
                    ASSIGNMENTTYPE = table.Column<string>(type: "CLOB", nullable: false),
                    VALIDFROM = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    VALIDTO = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffAssignments", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "StaffAvailabilities",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFFMEMBERID = table.Column<string>(type: "CLOB", nullable: false),
                    DAYOFWEEK = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STARTTIME = table.Column<string>(type: "CLOB", nullable: false),
                    ENDTIME = table.Column<string>(type: "CLOB", nullable: false),
                    ISAVAILABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffAvailabilities", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "StaffCompetencies",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFFMEMBERID = table.Column<string>(type: "CLOB", nullable: false),
                    COMPETENCYNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    LEVEL = table.Column<string>(type: "CLOB", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffCompetencies", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "StaffMembers",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IDENTITYUSERID = table.Column<string>(type: "CLOB", nullable: true),
                    FIRSTNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    LASTNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    EMAIL = table.Column<string>(type: "VARCHAR2(320)", maxLength: 320, nullable: true),
                    JOBTITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffMembers", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Certifications_TENANTID",
                table: "Certifications",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_EmploymentRecords_TENANTID",
                table: "EmploymentRecords",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_Qualifications_TENANTID",
                table: "Qualifications",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_StaffAssignments_TENANTID",
                table: "StaffAssignments",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_StaffAvailabilities_TENANTID",
                table: "StaffAvailabilities",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_StaffCompetencies_TENANTID",
                table: "StaffCompetencies",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_StaffMembers_TENANTID",
                table: "StaffMembers",
                column: "TENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Certifications");

            migrationBuilder.DropTable(
                name: "EmploymentRecords");

            migrationBuilder.DropTable(
                name: "Qualifications");

            migrationBuilder.DropTable(
                name: "StaffAssignments");

            migrationBuilder.DropTable(
                name: "StaffAvailabilities");

            migrationBuilder.DropTable(
                name: "StaffCompetencies");

            migrationBuilder.DropTable(
                name: "StaffMembers");
        }
    }
}
