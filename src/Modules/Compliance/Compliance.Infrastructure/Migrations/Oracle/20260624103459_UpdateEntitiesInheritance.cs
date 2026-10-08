using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.Oracle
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
            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "RetentionExecutions",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "RetentionExecutions",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "RetentionExecutions",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "RetentionExecutions",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "DsrStatusHistories",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "DsrStatusHistories",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "DsrStatusHistories",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "DsrStatusHistories",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "DsrModuleExecutions",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "DsrModuleExecutions",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "DsrModuleExecutions",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "DsrModuleExecutions",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "ConsentSnapshots",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "ConsentSnapshots",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "ConsentSnapshots",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "ConsentSnapshots",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "ConsentRecords",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "ConsentRecords",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "ConsentRecords",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "ConsentRecords",
                type: "RAW(16)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "RetentionExecutions");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "RetentionExecutions");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "RetentionExecutions");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "RetentionExecutions");

            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "DsrStatusHistories");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "DsrStatusHistories");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "DsrStatusHistories");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "DsrStatusHistories");

            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "DsrModuleExecutions");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "DsrModuleExecutions");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "DsrModuleExecutions");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "DsrModuleExecutions");

            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "ConsentSnapshots");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "ConsentSnapshots");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "ConsentSnapshots");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "ConsentSnapshots");

            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "ConsentRecords");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "ConsentRecords");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "ConsentRecords");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "ConsentRecords");
        }
    }
}
