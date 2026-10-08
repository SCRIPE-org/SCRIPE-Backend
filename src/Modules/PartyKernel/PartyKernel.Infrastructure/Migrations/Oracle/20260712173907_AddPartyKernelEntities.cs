using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddPartyKernelEntities type.
    /// </summary>
    public partial class AddPartyKernelEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Parties",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DISPLAYNAME = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: false),
                    LINKEDADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LINKEDUSERID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_Parties", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "ContactPoints",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PARTYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VALUE = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: false),
                    ISPRIMARY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_ContactPoints", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ContactPoints_Parties_PARTYID",
                        column: x => x.PARTYID,
                        principalTable: "Parties",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MergeCandidates",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRIMARYPARTYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DUPLICATEPARTYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MATCHSCORE = table.Column<decimal>(type: "DECIMAL(18, 2)", nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_MergeCandidates", x => x.ID);
                    table.ForeignKey(
                        name: "FK_MergeCandidates_Parties_DUPLICATEPARTYID",
                        column: x => x.DUPLICATEPARTYID,
                        principalTable: "Parties",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MergeCandidates_Parties_PRIMARYPARTYID",
                        column: x => x.PRIMARYPARTYID,
                        principalTable: "Parties",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PartyOrganizations",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PARTYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEGALNAME = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: false),
                    TAXID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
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
                    table.PrimaryKey("PK_PartyOrganizations", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PartyOrganizations_Parties_PARTYID",
                        column: x => x.PARTYID,
                        principalTable: "Parties",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PartyPeople",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PARTYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIRSTNAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    LASTNAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    DATEOFBIRTH = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISMINOR = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_PartyPeople", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PartyPeople_Parties_PARTYID",
                        column: x => x.PARTYID,
                        principalTable: "Parties",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PartyRelationships",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SOURCEPARTYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TARGETPARTYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RELATIONSHIPTYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_PartyRelationships", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PartyRelationships_Parties_SOURCEPARTYID",
                        column: x => x.SOURCEPARTYID,
                        principalTable: "Parties",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PartyRelationships_Parties_TARGETPARTYID",
                        column: x => x.TARGETPARTYID,
                        principalTable: "Parties",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PartyRoles",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PARTYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLETYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_PartyRoles", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PartyRoles_Parties_PARTYID",
                        column: x => x.PARTYID,
                        principalTable: "Parties",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContactPoints_PARTYID",
                table: "ContactPoints",
                column: "PARTYID");

            migrationBuilder.CreateIndex(
                name: "IX_ContactPoints_TENANTID",
                table: "ContactPoints",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_MergeCandidates_DUPLICATEPARTYID",
                table: "MergeCandidates",
                column: "DUPLICATEPARTYID");

            migrationBuilder.CreateIndex(
                name: "IX_MergeCandidates_PRIMARYPARTYID",
                table: "MergeCandidates",
                column: "PRIMARYPARTYID");

            migrationBuilder.CreateIndex(
                name: "IX_MergeCandidates_TENANTID",
                table: "MergeCandidates",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_Parties_TENANTID",
                table: "Parties",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_PartyOrganizations_PARTYID",
                table: "PartyOrganizations",
                column: "PARTYID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartyOrganizations_TENANTID",
                table: "PartyOrganizations",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_PartyPeople_PARTYID",
                table: "PartyPeople",
                column: "PARTYID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartyPeople_TENANTID",
                table: "PartyPeople",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_PartyRelationships_SOURCEPARTYID",
                table: "PartyRelationships",
                column: "SOURCEPARTYID");

            migrationBuilder.CreateIndex(
                name: "IX_PartyRelationships_TARGETPARTYID",
                table: "PartyRelationships",
                column: "TARGETPARTYID");

            migrationBuilder.CreateIndex(
                name: "IX_PartyRelationships_TENANTID",
                table: "PartyRelationships",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_PartyRoles_PARTYID",
                table: "PartyRoles",
                column: "PARTYID");

            migrationBuilder.CreateIndex(
                name: "IX_PartyRoles_TENANTID",
                table: "PartyRoles",
                column: "TENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContactPoints");

            migrationBuilder.DropTable(
                name: "MergeCandidates");

            migrationBuilder.DropTable(
                name: "PartyOrganizations");

            migrationBuilder.DropTable(
                name: "PartyPeople");

            migrationBuilder.DropTable(
                name: "PartyRelationships");

            migrationBuilder.DropTable(
                name: "PartyRoles");

            migrationBuilder.DropTable(
                name: "Parties");
        }
    }
}
