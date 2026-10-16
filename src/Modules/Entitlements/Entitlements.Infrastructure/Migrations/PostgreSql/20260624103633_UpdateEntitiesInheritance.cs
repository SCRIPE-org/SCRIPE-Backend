using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the UpdateEntitiesInheritance type.
    /// </summary>
    public partial class UpdateEntitiesInheritance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "feature_values_json",
                table: "TenantPlanVersions",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "TenantPlanPrices",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "TenantPlanPrices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "TenantPlanPrices",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "TenantPlanPrices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "SignupSessionAnswers",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "SignupSessionAnswers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "SignupSessionAnswers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "SignupSessionAnswers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "body_html",
                table: "LeadCommunicationLogs",
                type: "character varying(100000)",
                maxLength: 100000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "feature_values_json",
                table: "EditionVersions",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "EditionPrices",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "EditionPrices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "EditionPrices",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "EditionPrices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "EditionFeatures",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "EditionFeatures",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "EditionFeatures",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "EditionFeatures",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "created_at",
                table: "TenantPlanPrices");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "TenantPlanPrices");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "TenantPlanPrices");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "TenantPlanPrices");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "SignupSessionAnswers");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "SignupSessionAnswers");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "SignupSessionAnswers");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "SignupSessionAnswers");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "EditionPrices");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "EditionPrices");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "EditionPrices");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "EditionPrices");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "EditionFeatures");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "EditionFeatures");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "EditionFeatures");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "EditionFeatures");

            migrationBuilder.AlterColumn<string>(
                name: "feature_values_json",
                table: "TenantPlanVersions",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000);

            migrationBuilder.AlterColumn<string>(
                name: "body_html",
                table: "LeadCommunicationLogs",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100000)",
                oldMaxLength: 100000);

            migrationBuilder.AlterColumn<string>(
                name: "feature_values_json",
                table: "EditionVersions",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000);
        }
    }
}
