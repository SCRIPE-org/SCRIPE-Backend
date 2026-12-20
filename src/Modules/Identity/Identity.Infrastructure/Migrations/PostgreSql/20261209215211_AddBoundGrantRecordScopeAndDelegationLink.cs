using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddBoundGrantRecordScopeAndDelegationLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "delegation_id",
                schema: "identity",
                table: "scope_grants",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "record_scope",
                schema: "identity",
                table: "scope_grants",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "record_scope",
                schema: "identity",
                table: "role_permissions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_scope_grants_delegation_id",
                schema: "identity",
                table: "scope_grants",
                column: "delegation_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_scope_grants_delegation_id",
                schema: "identity",
                table: "scope_grants"
            );

            migrationBuilder.DropColumn(
                name: "delegation_id",
                schema: "identity",
                table: "scope_grants"
            );

            migrationBuilder.DropColumn(
                name: "record_scope",
                schema: "identity",
                table: "scope_grants"
            );

            migrationBuilder.DropColumn(
                name: "record_scope",
                schema: "identity",
                table: "role_permissions"
            );
        }
    }
}
