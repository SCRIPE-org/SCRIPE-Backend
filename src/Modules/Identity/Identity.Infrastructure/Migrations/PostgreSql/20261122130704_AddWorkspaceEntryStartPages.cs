using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddWorkspaceEntryStartPages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "admin_workspace_entry_preferences",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    context_key = table.Column<string>(
                        type: "character varying(64)",
                        unicode: false,
                        maxLength: 64,
                        nullable: false
                    ),
                    workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                    menu_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    row_version = table.Column<byte[]>(
                        type: "bytea",
                        maxLength: 16,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_admin_workspace_entry_preferences", x => x.id);
                    table.ForeignKey(
                        name: "FK_admin_workspace_entry_preferences_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_admin_workspace_entry_preferences_menu_items_menu_item_id",
                        column: x => x.menu_item_id,
                        principalSchema: "identity",
                        principalTable: "menu_items",
                        principalColumn: "id"
                    );
                    table.ForeignKey(
                        name: "FK_admin_workspace_entry_preferences_workspaces_workspace_id",
                        column: x => x.workspace_id,
                        principalSchema: "identity",
                        principalTable: "workspaces",
                        principalColumn: "id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "role_workspace_entry_policies",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                    menu_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_enforced = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: false
                    ),
                    row_version = table.Column<byte[]>(
                        type: "bytea",
                        maxLength: 16,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_workspace_entry_policies", x => x.id);
                    table.ForeignKey(
                        name: "FK_role_workspace_entry_policies_menu_items_menu_item_id",
                        column: x => x.menu_item_id,
                        principalSchema: "identity",
                        principalTable: "menu_items",
                        principalColumn: "id"
                    );
                    table.ForeignKey(
                        name: "FK_role_workspace_entry_policies_roles_role_id",
                        column: x => x.role_id,
                        principalSchema: "identity",
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_role_workspace_entry_policies_workspaces_workspace_id",
                        column: x => x.workspace_id,
                        principalSchema: "identity",
                        principalTable: "workspaces",
                        principalColumn: "id"
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADM_WS_ENTRY_ADM_CTX",
                schema: "identity",
                table: "admin_workspace_entry_preferences",
                columns: new[] { "admin_id", "context_key" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADM_WS_ENTRY_DEL",
                schema: "identity",
                table: "admin_workspace_entry_preferences",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADM_WS_ENTRY_MENU",
                schema: "identity",
                table: "admin_workspace_entry_preferences",
                column: "menu_item_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADM_WS_ENTRY_WS",
                schema: "identity",
                table: "admin_workspace_entry_preferences",
                column: "workspace_id"
            );

            migrationBuilder.CreateIndex(
                name: "UX_ADMIN_WS_ENTRY_PREF",
                schema: "identity",
                table: "admin_workspace_entry_preferences",
                columns: new[] { "admin_id", "context_key", "workspace_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_DEL",
                schema: "identity",
                table: "role_workspace_entry_policies",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_MENU",
                schema: "identity",
                table: "role_workspace_entry_policies",
                column: "menu_item_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_ROLE",
                schema: "identity",
                table: "role_workspace_entry_policies",
                column: "role_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_WS",
                schema: "identity",
                table: "role_workspace_entry_policies",
                column: "workspace_id"
            );

            migrationBuilder.CreateIndex(
                name: "UX_ROLE_WS_ENTRY_POL",
                schema: "identity",
                table: "role_workspace_entry_policies",
                columns: new[] { "role_id", "workspace_id" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "admin_workspace_entry_preferences",
                schema: "identity"
            );

            migrationBuilder.DropTable(name: "role_workspace_entry_policies", schema: "identity");
        }
    }
}
