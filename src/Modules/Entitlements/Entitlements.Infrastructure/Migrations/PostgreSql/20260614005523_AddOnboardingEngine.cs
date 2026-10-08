using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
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
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    edition_category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    question_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    min_selections = table.Column<int>(type: "integer", nullable: false),
                    max_selections = table.Column<int>(type: "integer", nullable: false),
                    is_required = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    depends_on_question_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    depends_on_answer_value = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    label_en = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    label_ar = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    hint_en = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    hint_ar = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    icon_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_OnboardingQuestions", x => x.id);
                    table.ForeignKey(
                        name: "FK_OnboardingQuestions_EditionCategories_edition_category_id",
                        column: x => x.edition_category_id,
                        principalTable: "EditionCategories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "RecommendationRules",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    edition_category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    condition_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    recommended_tier_level = table.Column<int>(type: "integer", nullable: true),
                    recommended_edition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    score_bonus = table.Column<int>(type: "integer", nullable: false),
                    reason_en = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    reason_ar = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_RecommendationRules", x => x.id);
                    table.ForeignKey(
                        name: "FK_RecommendationRules_EditionCategories_edition_category_id",
                        column: x => x.edition_category_id,
                        principalTable: "EditionCategories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_RecommendationRules_Editions_recommended_edition_id",
                        column: x => x.recommended_edition_id,
                        principalTable: "Editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "SignupSessionAnswers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    signup_session_ref = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    question_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    value_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    answered_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignupSessionAnswers", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "OnboardingAnswerOptions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    onboarding_question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    label_en = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    label_ar = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    sublabel_en = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    sublabel_ar = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    icon_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    signal_weight = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_OnboardingAnswerOptions", x => x.id);
                    table.ForeignKey(
                        name: "FK_OnboardingAnswerOptions_OnboardingQuestions_onboarding_ques~",
                        column: x => x.onboarding_question_id,
                        principalTable: "OnboardingQuestions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptions_is_deleted",
                table: "OnboardingAnswerOptions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptions_onboarding_question_id_value",
                table: "OnboardingAnswerOptions",
                columns: new[] { "onboarding_question_id", "value" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptions_sort_order",
                table: "OnboardingAnswerOptions",
                column: "sort_order");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_edition_category_id",
                table: "OnboardingQuestions",
                column: "edition_category_id");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_is_deleted",
                table: "OnboardingQuestions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_key",
                table: "OnboardingQuestions",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_sort_order",
                table: "OnboardingQuestions",
                column: "sort_order");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_edition_category_id",
                table: "RecommendationRules",
                column: "edition_category_id");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_is_deleted",
                table: "RecommendationRules",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_priority",
                table: "RecommendationRules",
                column: "priority");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_recommended_edition_id",
                table: "RecommendationRules",
                column: "recommended_edition_id");

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessionAnswers_is_deleted",
                table: "SignupSessionAnswers",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessionAnswers_signup_session_ref",
                table: "SignupSessionAnswers",
                column: "signup_session_ref");

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessionAnswers_signup_session_ref_question_key",
                table: "SignupSessionAnswers",
                columns: new[] { "signup_session_ref", "question_key" },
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
