using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddOnboardingEngine type.
    /// </summary>
    public partial class AddOnboardingEngine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OnboardingQuestions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    EDITIONCATEGORYID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    QUESTIONTYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    MINSELECTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAXSELECTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISREQUIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEPENDSONQUESTIONKEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    DEPENDSONANSWERVALUE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    LABELEN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    LABELAR = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    HINTEN = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    HINTAR = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    ICONKEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_OnboardingQuestions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OnboardingQuestions_EditionCategories_EDITIONCATEGORYID",
                        column: x => x.EDITIONCATEGORYID,
                        principalTable: "EditionCategories",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "RecommendationRules",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    EDITIONCATEGORYID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONDITIONJSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: false),
                    RECOMMENDEDTIERLEVEL = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    RECOMMENDEDEDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCOREBONUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REASONEN = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: false),
                    REASONAR = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: false),
                    PRIORITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_RecommendationRules", x => x.ID);
                    table.ForeignKey(
                        name: "FK_RecommendationRules_EditionCategories_EDITIONCATEGORYID",
                        column: x => x.EDITIONCATEGORYID,
                        principalTable: "EditionCategories",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_RecommendationRules_Editions_RECOMMENDEDEDITIONID",
                        column: x => x.RECOMMENDEDEDITIONID,
                        principalTable: "Editions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "SignupSessionAnswers",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SIGNUPSESSIONREF = table.Column<string>(type: "VARCHAR2(256)", maxLength: 256, nullable: false),
                    QUESTIONKEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    VALUEJSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: false),
                    ANSWEREDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignupSessionAnswers", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "OnboardingAnswerOptions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ONBOARDINGQUESTIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALUE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    LABELEN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    LABELAR = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    SUBLABELEN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SUBLABELAR = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ICONKEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SIGNALWEIGHT = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_OnboardingAnswerOptions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OnboardingAnswerOptions_OnboardingQuestions_ONBOARDINGQUESTIONID",
                        column: x => x.ONBOARDINGQUESTIONID,
                        principalTable: "OnboardingQuestions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptions_ISDELETED",
                table: "OnboardingAnswerOptions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptions_ONBOARDINGQUESTIONID_VALUE",
                table: "OnboardingAnswerOptions",
                columns: new[] { "ONBOARDINGQUESTIONID", "VALUE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptions_SORTORDER",
                table: "OnboardingAnswerOptions",
                column: "SORTORDER");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_EDITIONCATEGORYID",
                table: "OnboardingQuestions",
                column: "EDITIONCATEGORYID");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_ISDELETED",
                table: "OnboardingQuestions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_KEY",
                table: "OnboardingQuestions",
                column: "KEY",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_SORTORDER",
                table: "OnboardingQuestions",
                column: "SORTORDER");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_EDITIONCATEGORYID",
                table: "RecommendationRules",
                column: "EDITIONCATEGORYID");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_ISDELETED",
                table: "RecommendationRules",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_PRIORITY",
                table: "RecommendationRules",
                column: "PRIORITY");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_RECOMMENDEDEDITIONID",
                table: "RecommendationRules",
                column: "RECOMMENDEDEDITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessionAnswers_ISDELETED",
                table: "SignupSessionAnswers",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessionAnswers_SIGNUPSESSIONREF",
                table: "SignupSessionAnswers",
                column: "SIGNUPSESSIONREF");

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessionAnswers_SIGNUPSESSIONREF_QUESTIONKEY",
                table: "SignupSessionAnswers",
                columns: new[] { "SIGNUPSESSIONREF", "QUESTIONKEY" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OnboardingAnswerOptions");

            migrationBuilder.DropTable(
                name: "RecommendationRules");

            migrationBuilder.DropTable(
                name: "SignupSessionAnswers");

            migrationBuilder.DropTable(
                name: "OnboardingQuestions");
        }
    }
}
