using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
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
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EditionCategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    QuestionType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    MinSelections = table.Column<int>(type: "int", nullable: false),
                    MaxSelections = table.Column<int>(type: "int", nullable: false),
                    IsRequired = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    DependsOnQuestionKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DependsOnAnswerValue = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LabelEn = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    LabelAr = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    HintEn = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    HintAr = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IconKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_OnboardingQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OnboardingQuestions_EditionCategories_EditionCategoryId",
                        column: x => x.EditionCategoryId,
                        principalTable: "EditionCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "RecommendationRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    EditionCategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConditionJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    RecommendedTierLevel = table.Column<int>(type: "int", nullable: true),
                    RecommendedEditionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ScoreBonus = table.Column<int>(type: "int", nullable: false),
                    ReasonEn = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ReasonAr = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_RecommendationRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecommendationRules_EditionCategories_EditionCategoryId",
                        column: x => x.EditionCategoryId,
                        principalTable: "EditionCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_RecommendationRules_Editions_RecommendedEditionId",
                        column: x => x.RecommendedEditionId,
                        principalTable: "Editions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "SignupSessionAnswers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SignupSessionRef = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    QuestionKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ValueJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    AnsweredAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignupSessionAnswers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OnboardingAnswerOptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OnboardingQuestionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LabelEn = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    LabelAr = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SublabelEn = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SublabelAr = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IconKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    SignalWeight = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_OnboardingAnswerOptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OnboardingAnswerOptions_OnboardingQuestions_OnboardingQuestionId",
                        column: x => x.OnboardingQuestionId,
                        principalTable: "OnboardingQuestions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptions_IsDeleted",
                table: "OnboardingAnswerOptions",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptions_OnboardingQuestionId_Value",
                table: "OnboardingAnswerOptions",
                columns: new[] { "OnboardingQuestionId", "Value" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingAnswerOptions_SortOrder",
                table: "OnboardingAnswerOptions",
                column: "SortOrder");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_EditionCategoryId",
                table: "OnboardingQuestions",
                column: "EditionCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_IsDeleted",
                table: "OnboardingQuestions",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_Key",
                table: "OnboardingQuestions",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingQuestions_SortOrder",
                table: "OnboardingQuestions",
                column: "SortOrder");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_EditionCategoryId",
                table: "RecommendationRules",
                column: "EditionCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_IsDeleted",
                table: "RecommendationRules",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_Priority",
                table: "RecommendationRules",
                column: "Priority");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationRules_RecommendedEditionId",
                table: "RecommendationRules",
                column: "RecommendedEditionId");

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessionAnswers_IsDeleted",
                table: "SignupSessionAnswers",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessionAnswers_SignupSessionRef",
                table: "SignupSessionAnswers",
                column: "SignupSessionRef");

            migrationBuilder.CreateIndex(
                name: "IX_SignupSessionAnswers_SignupSessionRef_QuestionKey",
                table: "SignupSessionAnswers",
                columns: new[] { "SignupSessionRef", "QuestionKey" },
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
