using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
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
                name: "FEATUREVALUESJSON",
                table: "TenantPlanVersions",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "TenantPlanPrices",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "TenantPlanPrices",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "TenantPlanPrices",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "TenantPlanPrices",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "SignupSessionAnswers",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "SignupSessionAnswers",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "SignupSessionAnswers",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "SignupSessionAnswers",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "FEATUREVALUESJSON",
                table: "EditionVersions",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "EditionPrices",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "EditionPrices",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "EditionPrices",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "EditionPrices",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "EditionFeatures",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "EditionFeatures",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "EditionFeatures",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "EditionFeatures",
                type: "RAW(16)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "TenantPlanPrices");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "TenantPlanPrices");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "TenantPlanPrices");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "TenantPlanPrices");

            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "SignupSessionAnswers");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "SignupSessionAnswers");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "SignupSessionAnswers");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "SignupSessionAnswers");

            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "EditionPrices");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "EditionPrices");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "EditionPrices");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "EditionPrices");

            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "EditionFeatures");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "EditionFeatures");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "EditionFeatures");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "EditionFeatures");

            migrationBuilder.AlterColumn<string>(
                name: "FEATUREVALUESJSON",
                table: "TenantPlanVersions",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(4000)",
                oldMaxLength: 4000);

            migrationBuilder.AlterColumn<string>(
                name: "FEATUREVALUESJSON",
                table: "EditionVersions",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(4000)",
                oldMaxLength: 4000);
        }
    }
}
