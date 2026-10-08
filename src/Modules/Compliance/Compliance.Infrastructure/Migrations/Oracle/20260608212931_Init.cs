using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the Init type.
    /// </summary>
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DataInventoryItems",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODULENAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ENTITYNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    FIELDNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    NOTE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    DATACATEGORY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ISANONYMIZEDONERASURE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISINCLUDEDINEXPORT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LEGALBASIS = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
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
                    table.PrimaryKey("PK_DataInventoryItems", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "RegulationProfiles",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    JURISDICTION = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    DSRDEADLINEDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEFAULTRETENTIONJSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    REFERENCEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CURRENTCONSENTVERSION = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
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
                    table.PrimaryKey("PK_RegulationProfiles", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "ComplianceReports",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REPORTTYPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    TITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    REGULATIONPROFILEID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PERIODSTART = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PERIODEND = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    FILEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    FILESIZEBYTES = table.Column<long>(type: "NUMBER(19)", nullable: true),
                    ISREADY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    GENERATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_ComplianceReports", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ComplianceReports_RegulationProfiles_REGULATIONPROFILEID",
                        column: x => x.REGULATIONPROFILEID,
                        principalTable: "RegulationProfiles",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ConsentPurposes",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REGULATIONPROFILEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAMEAR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    DESCRIPTIONAR = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    LEGALBASIS = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    ISREQUIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_ConsentPurposes", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ConsentPurposes_RegulationProfiles_REGULATIONPROFILEID",
                        column: x => x.REGULATIONPROFILEID,
                        principalTable: "RegulationProfiles",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DataSubjectRequests",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECTTYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBJECTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECTEMAIL = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: false),
                    REQUESTTYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REGULATIONPROFILEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEADLINE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ASSIGNEDTOADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESOLUTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    EXPORTFILEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    EXPORTGENERATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    COMPLETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ERASURECONFIRMED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ERASUREEXECUTEAFTER = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REQUESTERNOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_DataSubjectRequests", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DataSubjectRequests_RegulationProfiles_REGULATIONPROFILEID",
                        column: x => x.REGULATIONPROFILEID,
                        principalTable: "RegulationProfiles",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RetentionPolicies",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REGULATIONPROFILEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CATEGORY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RETENTIONDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MINRETENTIONDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAXRETENTIONDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXPIRYACTION = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    NEXTEVALUATIONAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_RetentionPolicies", x => x.ID);
                    table.ForeignKey(
                        name: "FK_RetentionPolicies_RegulationProfiles_REGULATIONPROFILEID",
                        column: x => x.REGULATIONPROFILEID,
                        principalTable: "RegulationProfiles",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConsentRecords",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECTTYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBJECTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PURPOSEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONSENTVERSION = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    IPADDRESS = table.Column<string>(type: "VARCHAR2(45)", maxLength: 45, nullable: true),
                    USERAGENT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    REGULATIONBASIS = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    COLLECTIONMETHOD = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    RECORDEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConsentRecords", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ConsentRecords_ConsentPurposes_PURPOSEID",
                        column: x => x.PURPOSEID,
                        principalTable: "ConsentPurposes",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConsentSnapshots",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECTTYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBJECTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PURPOSEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CURRENTACTION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONSENTVERSION = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    LASTUPDATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REQUIRESRECONSENT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConsentSnapshots", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ConsentSnapshots_ConsentPurposes_PURPOSEID",
                        column: x => x.PURPOSEID,
                        principalTable: "ConsentPurposes",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DsrModuleExecutions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATASUBJECTREQUESTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MODULENAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ISCOMPLETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PROCESSEDCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    RETRYCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    COMPLETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    STARTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DsrModuleExecutions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DsrModuleExecutions_DataSubjectRequests_DATASUBJECTREQUESTID",
                        column: x => x.DATASUBJECTREQUESTID,
                        principalTable: "DataSubjectRequests",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DsrStatusHistories",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATASUBJECTREQUESTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FROMSTATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOSTATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CHANGEDBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    OCCURREDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DsrStatusHistories", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DsrStatusHistories_DataSubjectRequests_DATASUBJECTREQUESTID",
                        column: x => x.DATASUBJECTREQUESTID,
                        principalTable: "DataSubjectRequests",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RetentionExecutions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RETENTIONPOLICYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RECORDSPROCESSED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RECORDSANONYMIZED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RECORDSDELETED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISSUCCESSFUL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    STARTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    COMPLETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RetentionExecutions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_RetentionExecutions_RetentionPolicies_RETENTIONPOLICYID",
                        column: x => x.RETENTIONPOLICYID,
                        principalTable: "RetentionPolicies",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ComplianceReports_REGULATIONPROFILEID",
                table: "ComplianceReports",
                column: "REGULATIONPROFILEID");

            migrationBuilder.CreateIndex(
                name: "IX_ComplianceReports_TENANTID",
                table: "ComplianceReports",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_ConsentPurposes_REGULATIONPROFILEID_KEY",
                table: "ConsentPurposes",
                columns: new[] { "REGULATIONPROFILEID", "KEY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConsentRecords_PURPOSEID",
                table: "ConsentRecords",
                column: "PURPOSEID");

            migrationBuilder.CreateIndex(
                name: "IX_ConsentRecords_TENANTID_SUBJECTID",
                table: "ConsentRecords",
                columns: new[] { "TENANTID", "SUBJECTID" });

            migrationBuilder.CreateIndex(
                name: "IX_ConsentSnapshots_PURPOSEID",
                table: "ConsentSnapshots",
                column: "PURPOSEID");

            migrationBuilder.CreateIndex(
                name: "IX_ConsentSnapshots_TENANTID_SUBJECTID_PURPOSEID",
                table: "ConsentSnapshots",
                columns: new[] { "TENANTID", "SUBJECTID", "PURPOSEID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DataInventoryItems_TENANTID",
                table: "DataInventoryItems",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_DataInventoryItems_TENANTID_MODULENAME_ENTITYNAME_FIELDNAME",
                table: "DataInventoryItems",
                columns: new[] { "TENANTID", "MODULENAME", "ENTITYNAME", "FIELDNAME" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DataSubjectRequests_REGULATIONPROFILEID",
                table: "DataSubjectRequests",
                column: "REGULATIONPROFILEID");

            migrationBuilder.CreateIndex(
                name: "IX_DataSubjectRequests_STATUS",
                table: "DataSubjectRequests",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_DataSubjectRequests_TENANTID",
                table: "DataSubjectRequests",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_DsrModuleExecutions_DATASUBJECTREQUESTID_MODULENAME",
                table: "DsrModuleExecutions",
                columns: new[] { "DATASUBJECTREQUESTID", "MODULENAME" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DsrStatusHistories_DATASUBJECTREQUESTID",
                table: "DsrStatusHistories",
                column: "DATASUBJECTREQUESTID");

            migrationBuilder.CreateIndex(
                name: "IX_RegulationProfiles_CODE",
                table: "RegulationProfiles",
                column: "CODE",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RetentionExecutions_RETENTIONPOLICYID",
                table: "RetentionExecutions",
                column: "RETENTIONPOLICYID");

            migrationBuilder.CreateIndex(
                name: "IX_RetentionPolicies_REGULATIONPROFILEID",
                table: "RetentionPolicies",
                column: "REGULATIONPROFILEID");

            migrationBuilder.CreateIndex(
                name: "IX_RetentionPolicies_TENANTID",
                table: "RetentionPolicies",
                column: "TENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ComplianceReports");

            migrationBuilder.DropTable(
                name: "ConsentRecords");

            migrationBuilder.DropTable(
                name: "ConsentSnapshots");

            migrationBuilder.DropTable(
                name: "DataInventoryItems");

            migrationBuilder.DropTable(
                name: "DsrModuleExecutions");

            migrationBuilder.DropTable(
                name: "DsrStatusHistories");

            migrationBuilder.DropTable(
                name: "RetentionExecutions");

            migrationBuilder.DropTable(
                name: "ConsentPurposes");

            migrationBuilder.DropTable(
                name: "DataSubjectRequests");

            migrationBuilder.DropTable(
                name: "RetentionPolicies");

            migrationBuilder.DropTable(
                name: "RegulationProfiles");
        }
    }
}
