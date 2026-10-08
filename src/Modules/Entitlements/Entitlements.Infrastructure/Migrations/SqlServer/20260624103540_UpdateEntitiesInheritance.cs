using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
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
                name: "FeatureValuesJson",
                table: "TenantPlanVersions",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "TenantPlanPrices",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "TenantPlanPrices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "TenantPlanPrices",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "TenantPlanPrices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "SignupSessionAnswers",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "SignupSessionAnswers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "SignupSessionAnswers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "SignupSessionAnswers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "FeatureValuesJson",
                table: "EditionVersions",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "EditionPrices",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "EditionPrices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "EditionPrices",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "EditionPrices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "EditionFeatures",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "EditionFeatures",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "EditionFeatures",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "EditionFeatures",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "TenantPlanPrices");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "TenantPlanPrices");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "TenantPlanPrices");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "TenantPlanPrices");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "SignupSessionAnswers");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "SignupSessionAnswers");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "SignupSessionAnswers");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "SignupSessionAnswers");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "EditionPrices");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "EditionPrices");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "EditionPrices");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "EditionPrices");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "EditionFeatures");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "EditionFeatures");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "EditionFeatures");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "EditionFeatures");

            migrationBuilder.AlterColumn<string>(
                name: "FeatureValuesJson",
                table: "TenantPlanVersions",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(4000)",
                oldMaxLength: 4000);

            migrationBuilder.AlterColumn<string>(
                name: "FeatureValuesJson",
                table: "EditionVersions",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(4000)",
                oldMaxLength: 4000);
        }
    }
}
