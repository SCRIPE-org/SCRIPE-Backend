using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddWorkspaceEntryStartPages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdminWorkspaceEntryPreferences",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContextKey = table.Column<string>(
                        type: "varchar(64)",
                        unicode: false,
                        maxLength: 64,
                        nullable: false
                    ),
                    WorkspaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MenuItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(
                        type: "varbinary(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminWorkspaceEntryPreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminWorkspaceEntryPreferences_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_AdminWorkspaceEntryPreferences_MenuItems_MenuItemId",
                        column: x => x.MenuItemId,
                        principalSchema: "identity",
                        principalTable: "MenuItems",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_AdminWorkspaceEntryPreferences_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalSchema: "identity",
                        principalTable: "Workspaces",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "RoleWorkspaceEntryPolicies",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MenuItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsEnforced = table.Column<bool>(
                        type: "bit",
                        nullable: false,
                        defaultValue: false
                    ),
                    RowVersion = table.Column<byte[]>(
                        type: "varbinary(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleWorkspaceEntryPolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoleWorkspaceEntryPolicies_MenuItems_MenuItemId",
                        column: x => x.MenuItemId,
                        principalSchema: "identity",
                        principalTable: "MenuItems",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_RoleWorkspaceEntryPolicies_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "identity",
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_RoleWorkspaceEntryPolicies_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalSchema: "identity",
                        principalTable: "Workspaces",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADM_WS_ENTRY_ADM_CTX",
                schema: "identity",
                table: "AdminWorkspaceEntryPreferences",
                columns: new[] { "AdminId", "ContextKey" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADM_WS_ENTRY_DEL",
                schema: "identity",
                table: "AdminWorkspaceEntryPreferences",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADM_WS_ENTRY_MENU",
                schema: "identity",
                table: "AdminWorkspaceEntryPreferences",
                column: "MenuItemId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADM_WS_ENTRY_WS",
                schema: "identity",
                table: "AdminWorkspaceEntryPreferences",
                column: "WorkspaceId"
            );

            migrationBuilder.CreateIndex(
                name: "UX_ADMIN_WS_ENTRY_PREF",
                schema: "identity",
                table: "AdminWorkspaceEntryPreferences",
                columns: new[] { "AdminId", "ContextKey", "WorkspaceId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_DEL",
                schema: "identity",
                table: "RoleWorkspaceEntryPolicies",
                column: "IsDeleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_MENU",
                schema: "identity",
                table: "RoleWorkspaceEntryPolicies",
                column: "MenuItemId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_ROLE",
                schema: "identity",
                table: "RoleWorkspaceEntryPolicies",
                column: "RoleId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_WS",
                schema: "identity",
                table: "RoleWorkspaceEntryPolicies",
                column: "WorkspaceId"
            );

            migrationBuilder.CreateIndex(
                name: "UX_ROLE_WS_ENTRY_POL",
                schema: "identity",
                table: "RoleWorkspaceEntryPolicies",
                columns: new[] { "RoleId", "WorkspaceId" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AdminWorkspaceEntryPreferences", schema: "identity");

            migrationBuilder.DropTable(name: "RoleWorkspaceEntryPolicies", schema: "identity");
        }
    }
}
