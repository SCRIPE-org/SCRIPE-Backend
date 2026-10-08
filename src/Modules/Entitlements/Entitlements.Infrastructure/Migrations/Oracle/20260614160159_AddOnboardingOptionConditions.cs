using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddOnboardingOptionConditions type.
    /// </summary>
    public partial class AddOnboardingOptionConditions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RELEVANCEBOOST",
                table: "OnboardingAnswerOptions",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "OnboardingAnswerOptionConditions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ANSWEROPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DEPENDSONQUESTIONKEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    MATCHVALUESRAW = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: false),
                    MATCHMODE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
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
                    table.PrimaryKey("PK_OnboardingAnswerOptionConditions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OnboardingAnswerOptionConditions_OnboardingAnswerOptions_ANSWEROPTIONID",
                        column: x => x.ANSWEROPTIONID,
                        principalTable: "OnboardingAnswerOptions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptionConditions_ANSWEROPTIONID",
                table: "OnboardingAnswerOptionConditions",
                column: "ANSWEROPTIONID");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptionConditions_DEPENDSONQUESTIONKEY",
                table: "OnboardingAnswerOptionConditions",
                column: "DEPENDSONQUESTIONKEY");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptionConditions_ISDELETED",
                table: "OnboardingAnswerOptionConditions",
                column: "ISDELETED");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OnboardingAnswerOptionConditions");

            migrationBuilder.DropColumn(
                name: "RELEVANCEBOOST",
                table: "OnboardingAnswerOptions");
        }
    }
}
