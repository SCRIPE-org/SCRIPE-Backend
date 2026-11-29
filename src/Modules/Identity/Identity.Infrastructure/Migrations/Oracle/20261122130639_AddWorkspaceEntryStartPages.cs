using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddWorkspaceEntryStartPages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ADMIN_WORKSPACE_ENTRY_PREFERENCES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CONTEXT_KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        unicode: false,
                        maxLength: 64,
                        nullable: false
                    ),
                    WORKSPACE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MENU_ITEM_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(
                        type: "RAW(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ADMIN_WORKSPACE_ENTRY_PREFERENCES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_WORKSPACE_ENTRY_PREFERENCES_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_ADMIN_WORKSPACE_ENTRY_PREFERENCES_MENU_ITEMS_MENU_ITEM_ID",
                        column: x => x.MENU_ITEM_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "MENU_ITEMS",
                        principalColumn: "ID"
                    );
                    table.ForeignKey(
                        name: "FK_ADMIN_WORKSPACE_ENTRY_PREFERENCES_WORKSPACES_WORKSPACE_ID",
                        column: x => x.WORKSPACE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "WORKSPACES",
                        principalColumn: "ID"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ROLE_WORKSPACE_ENTRY_POLICIES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    WORKSPACE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MENU_ITEM_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_ENFORCED = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: false
                    ),
                    ROW_VERSION = table.Column<byte[]>(
                        type: "RAW(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ROLE_WORKSPACE_ENTRY_POLICIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ROLE_WORKSPACE_ENTRY_POLICIES_MENU_ITEMS_MENU_ITEM_ID",
                        column: x => x.MENU_ITEM_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "MENU_ITEMS",
                        principalColumn: "ID"
                    );
                    table.ForeignKey(
                        name: "FK_ROLE_WORKSPACE_ENTRY_POLICIES_ROLES_ROLE_ID",
                        column: x => x.ROLE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_ROLE_WORKSPACE_ENTRY_POLICIES_WORKSPACES_WORKSPACE_ID",
                        column: x => x.WORKSPACE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "WORKSPACES",
                        principalColumn: "ID"
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADM_WS_ENTRY_ADM_CTX",
                schema: "IDENTITY",
                table: "ADMIN_WORKSPACE_ENTRY_PREFERENCES",
                columns: new[] { "ADMIN_ID", "CONTEXT_KEY" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADM_WS_ENTRY_DEL",
                schema: "IDENTITY",
                table: "ADMIN_WORKSPACE_ENTRY_PREFERENCES",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADM_WS_ENTRY_MENU",
                schema: "IDENTITY",
                table: "ADMIN_WORKSPACE_ENTRY_PREFERENCES",
                column: "MENU_ITEM_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADM_WS_ENTRY_WS",
                schema: "IDENTITY",
                table: "ADMIN_WORKSPACE_ENTRY_PREFERENCES",
                column: "WORKSPACE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "UX_ADMIN_WS_ENTRY_PREF",
                schema: "IDENTITY",
                table: "ADMIN_WORKSPACE_ENTRY_PREFERENCES",
                columns: new[] { "ADMIN_ID", "CONTEXT_KEY", "WORKSPACE_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_DEL",
                schema: "IDENTITY",
                table: "ROLE_WORKSPACE_ENTRY_POLICIES",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_MENU",
                schema: "IDENTITY",
                table: "ROLE_WORKSPACE_ENTRY_POLICIES",
                column: "MENU_ITEM_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_ROLE",
                schema: "IDENTITY",
                table: "ROLE_WORKSPACE_ENTRY_POLICIES",
                column: "ROLE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_WS",
                schema: "IDENTITY",
                table: "ROLE_WORKSPACE_ENTRY_POLICIES",
                column: "WORKSPACE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "UX_ROLE_WS_ENTRY_POL",
                schema: "IDENTITY",
                table: "ROLE_WORKSPACE_ENTRY_POLICIES",
                columns: new[] { "ROLE_ID", "WORKSPACE_ID" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ADMIN_WORKSPACE_ENTRY_PREFERENCES",
                schema: "IDENTITY"
            );

            migrationBuilder.DropTable(name: "ROLE_WORKSPACE_ENTRY_POLICIES", schema: "IDENTITY");
        }
    }
}
