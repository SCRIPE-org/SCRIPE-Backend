using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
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
                name: "RelevanceBoost",
                table: "OnboardingAnswerOptions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "OnboardingAnswerOptionConditions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnswerOptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DependsOnQuestionKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    MatchValuesRaw = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    MatchMode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OnboardingAnswerOptionConditions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OnboardingAnswerOptionConditions_OnboardingAnswerOptions_AnswerOptionId",
                        column: x => x.AnswerOptionId,
                        principalTable: "OnboardingAnswerOptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptionConditions_AnswerOptionId",
                table: "OnboardingAnswerOptionConditions",
                column: "AnswerOptionId");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptionConditions_DependsOnQuestionKey",
                table: "OnboardingAnswerOptionConditions",
                column: "DependsOnQuestionKey");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptionConditions_IsDeleted",
                table: "OnboardingAnswerOptionConditions",
                column: "IsDeleted");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OnboardingAnswerOptionConditions");

            migrationBuilder.DropColumn(
                name: "RelevanceBoost",
                table: "OnboardingAnswerOptions");
        }
    }
}
