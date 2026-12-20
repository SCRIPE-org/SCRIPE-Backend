using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddBoundGrantRecordScopeAndDelegationLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DELEGATION_ID",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "RECORD_SCOPE",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                type: "VARCHAR2(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "RECORD_SCOPE",
                schema: "IDENTITY",
                table: "ROLE_PERMISSIONS",
                type: "VARCHAR2(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_SCOPE_GRANTS_DELEGATION_ID",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                column: "DELEGATION_ID"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SCOPE_GRANTS_DELEGATION_ID",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS"
            );

            migrationBuilder.DropColumn(
                name: "DELEGATION_ID",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS"
            );

            migrationBuilder.DropColumn(
                name: "RECORD_SCOPE",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS"
            );

            migrationBuilder.DropColumn(
                name: "RECORD_SCOPE",
                schema: "IDENTITY",
                table: "ROLE_PERMISSIONS"
            );
        }
    }
}
