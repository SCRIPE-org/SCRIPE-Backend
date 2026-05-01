using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddComplianceFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DATAINVENTORYITEMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MODULENAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ENTITYNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    FIELDNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_DATAINVENTORYITEMS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "REGULATIONPROFILES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    JURISDICTION = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    DSRDEADLINEDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEFAULTRETENTIONJSON = table.Column<string>(type: "CLOB", maxLength: 5000, nullable: true),
                    REFERENCEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_REGULATIONPROFILES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "COMPLIANCEREPORTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REPORTTYPE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    TITLE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    REGULATIONPROFILEID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PERIODSTART = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PERIODEND = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    FILEURL = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_COMPLIANCEREPORTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_COMPLIANCEREPORTS_REGULATIONPROFILES_REGULATIONPROFILEID",
                        column: x => x.REGULATIONPROFILEID,
                        principalTable: "REGULATIONPROFILES",
                        principalColumn: "ID");
                });

            migrationBuilder.CreateTable(
                name: "CONSENTPURPOSES",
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
                    table.PrimaryKey("PK_CONSENTPURPOSES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CONSENTPURPOSES_REGULATIONPROFILES_REGULATIONPROFILEID",
                        column: x => x.REGULATIONPROFILEID,
                        principalTable: "REGULATIONPROFILES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DATASUBJECTREQUESTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECTTYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBJECTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECTEMAIL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    REQUESTTYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REGULATIONPROFILEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEADLINE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ASSIGNEDTOADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESOLUTION = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    EXPORTFILEURL = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    EXPORTGENERATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    COMPLETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ERASURECONFIRMED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ERASUREEXECUTEAFTER = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REQUESTERNOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_DATASUBJECTREQUESTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DATASUBJECTREQUESTS_REGULATIONPROFILES_REGULATIONPROFILEID",
                        column: x => x.REGULATIONPROFILEID,
                        principalTable: "REGULATIONPROFILES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RETENTIONPOLICIES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REGULATIONPROFILEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CATEGORY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RETENTIONDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MINRETENTIONDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAXRETENTIONDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXPIRYACTION = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: false),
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
                    table.PrimaryKey("PK_RETENTIONPOLICIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_RETENTIONPOLICIES_REGULATIONPROFILES_REGULATIONPROFILEID",
                        column: x => x.REGULATIONPROFILEID,
                        principalTable: "REGULATIONPROFILES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CONSENTRECORDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECTTYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBJECTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PURPOSEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONSENTVERSION = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    IPADDRESS = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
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
                    table.PrimaryKey("PK_CONSENTRECORDS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CONSENTRECORDS_CONSENTPURPOSES_PURPOSEID",
                        column: x => x.PURPOSEID,
                        principalTable: "CONSENTPURPOSES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CONSENTSNAPSHOTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECTTYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBJECTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PURPOSEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CURRENTACTION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONSENTVERSION = table.Column<string>(type: "CLOB", nullable: false),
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
                    table.PrimaryKey("PK_CONSENTSNAPSHOTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CONSENTSNAPSHOTS_CONSENTPURPOSES_PURPOSEID",
                        column: x => x.PURPOSEID,
                        principalTable: "CONSENTPURPOSES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DSRMODULEEXECUTIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATASUBJECTREQUESTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MODULENAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ISCOMPLETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PROCESSEDCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_DSRMODULEEXECUTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DSRMODULEEXECUTIONS_DATASUBJECTREQUESTS_DATASUBJECTREQUESTID",
                        column: x => x.DATASUBJECTREQUESTID,
                        principalTable: "DATASUBJECTREQUESTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DSRSTATUSHISTORIES",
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
                    table.PrimaryKey("PK_DSRSTATUSHISTORIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DSRSTATUSHISTORIES_DATASUBJECTREQUESTS_DATASUBJECTREQUESTID",
                        column: x => x.DATASUBJECTREQUESTID,
                        principalTable: "DATASUBJECTREQUESTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RETENTIONEXECUTIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RETENTIONPOLICYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RECORDSPROCESSED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RECORDSANONYMIZED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RECORDSDELETED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISSUCCESSFUL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_RETENTIONEXECUTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_RETENTIONEXECUTIONS_RETENTIONPOLICIES_RETENTIONPOLICYID",
                        column: x => x.RETENTIONPOLICYID,
                        principalTable: "RETENTIONPOLICIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_COMPLIANCEREPORTS_REGULATIONPROFILEID",
                table: "COMPLIANCEREPORTS",
                column: "REGULATIONPROFILEID");

            migrationBuilder.CreateIndex(
                name: "IX_CONSENTPURPOSES_REGULATIONPROFILEID",
                table: "CONSENTPURPOSES",
                column: "REGULATIONPROFILEID");

            migrationBuilder.CreateIndex(
                name: "IX_CONSENTRECORDS_PURPOSEID",
                table: "CONSENTRECORDS",
                column: "PURPOSEID");

            migrationBuilder.CreateIndex(
                name: "IX_CONSENTSNAPSHOTS_PURPOSEID",
                table: "CONSENTSNAPSHOTS",
                column: "PURPOSEID");

            migrationBuilder.CreateIndex(
                name: "IX_DATASUBJECTREQUESTS_REGULATIONPROFILEID",
                table: "DATASUBJECTREQUESTS",
                column: "REGULATIONPROFILEID");

            migrationBuilder.CreateIndex(
                name: "IX_DSRMODULEEXECUTIONS_DATASUBJECTREQUESTID",
                table: "DSRMODULEEXECUTIONS",
                column: "DATASUBJECTREQUESTID");

            migrationBuilder.CreateIndex(
                name: "IX_DSRSTATUSHISTORIES_DATASUBJECTREQUESTID",
                table: "DSRSTATUSHISTORIES",
                column: "DATASUBJECTREQUESTID");

            migrationBuilder.CreateIndex(
                name: "IX_RETENTIONEXECUTIONS_RETENTIONPOLICYID",
                table: "RETENTIONEXECUTIONS",
                column: "RETENTIONPOLICYID");

            migrationBuilder.CreateIndex(
                name: "IX_RETENTIONPOLICIES_REGULATIONPROFILEID",
                table: "RETENTIONPOLICIES",
                column: "REGULATIONPROFILEID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "COMPLIANCEREPORTS");

            migrationBuilder.DropTable(
                name: "CONSENTRECORDS");

            migrationBuilder.DropTable(
                name: "CONSENTSNAPSHOTS");

            migrationBuilder.DropTable(
                name: "DATAINVENTORYITEMS");

            migrationBuilder.DropTable(
                name: "DSRMODULEEXECUTIONS");

            migrationBuilder.DropTable(
                name: "DSRSTATUSHISTORIES");

            migrationBuilder.DropTable(
                name: "RETENTIONEXECUTIONS");

            migrationBuilder.DropTable(
                name: "CONSENTPURPOSES");

            migrationBuilder.DropTable(
                name: "DATASUBJECTREQUESTS");

            migrationBuilder.DropTable(
                name: "RETENTIONPOLICIES");

            migrationBuilder.DropTable(
                name: "REGULATIONPROFILES");
        }
    }
}
