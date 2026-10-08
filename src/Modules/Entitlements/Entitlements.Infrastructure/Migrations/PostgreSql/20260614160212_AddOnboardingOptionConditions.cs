using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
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
                name: "relevance_boost",
                table: "OnboardingAnswerOptions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "OnboardingAnswerOptionConditions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    answer_option_id = table.Column<Guid>(type: "uuid", nullable: false),
                    depends_on_question_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    match_values_raw = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    match_mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OnboardingAnswerOptionConditions", x => x.id);
                    table.ForeignKey(
                        name: "FK_OnboardingAnswerOptionConditions_OnboardingAnswerOptions_an~",
                        column: x => x.answer_option_id,
                        principalTable: "OnboardingAnswerOptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptionConditions_answer_option_id",
                table: "OnboardingAnswerOptionConditions",
                column: "answer_option_id");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptionConditions_depends_on_question_key",
                table: "OnboardingAnswerOptionConditions",
                column: "depends_on_question_key");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptionConditions_is_deleted",
                table: "OnboardingAnswerOptionConditions",
                column: "is_deleted");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OnboardingAnswerOptionConditions");

            migrationBuilder.DropColumn(
                name: "relevance_boost",
                table: "OnboardingAnswerOptions");
        }
    }
}
