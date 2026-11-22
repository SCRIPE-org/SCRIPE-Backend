using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "partykernel");

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "partykernel",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    handler_name = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    processed_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox_messages", x => new { x.event_id, x.handler_name });
                }
            );

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "partykernel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    content = table.Column<string>(type: "text", nullable: false),
                    occurred_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    processed_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    error = table.Column<string>(type: "text", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "parties",
                schema: "partykernel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    type = table.Column<int>(type: "integer", nullable: false),
                    display_name = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    linked_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    linked_user_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_parties", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "party_tenant_usages",
                schema: "partykernel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    used = table.Column<int>(type: "integer", nullable: false),
                    revision = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_party_tenant_usages", x => x.id);
                    table.CheckConstraint("CK_party_tenant_usages_used_nonnegative", "used >= 0");
                }
            );

            migrationBuilder.CreateTable(
                name: "contact_points",
                schema: "partykernel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<int>(type: "integer", nullable: false),
                    value = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_contact_points", x => x.id);
                    table.ForeignKey(
                        name: "FK_contact_points_parties_party_id",
                        column: x => x.party_id,
                        principalSchema: "partykernel",
                        principalTable: "parties",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "merge_candidates",
                schema: "partykernel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    primary_party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    duplicate_party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    match_score = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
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
                    table.PrimaryKey("PK_merge_candidates", x => x.id);
                    table.ForeignKey(
                        name: "FK_merge_candidates_parties_duplicate_party_id",
                        column: x => x.duplicate_party_id,
                        principalSchema: "partykernel",
                        principalTable: "parties",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_merge_candidates_parties_primary_party_id",
                        column: x => x.primary_party_id,
                        principalSchema: "partykernel",
                        principalTable: "parties",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "party_organization_create_receipts",
                schema: "partykernel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key_hash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    request_hash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    party_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_party_organization_create_receipts", x => x.id);
                    table.ForeignKey(
                        name: "FK_party_organization_create_receipts_parties_party_id",
                        column: x => x.party_id,
                        principalSchema: "partykernel",
                        principalTable: "parties",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "party_organizations",
                schema: "partykernel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    legal_name = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    tax_id = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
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
                    table.PrimaryKey("PK_party_organizations", x => x.id);
                    table.ForeignKey(
                        name: "FK_party_organizations_parties_party_id",
                        column: x => x.party_id,
                        principalSchema: "partykernel",
                        principalTable: "parties",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "party_people",
                schema: "partykernel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    full_name = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    given_name = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    middle_names = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    family_name = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    first_name = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    last_name = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    date_of_birth = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_minor = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_party_people", x => x.id);
                    table.ForeignKey(
                        name: "FK_party_people_parties_party_id",
                        column: x => x.party_id,
                        principalSchema: "partykernel",
                        principalTable: "parties",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "party_person_create_receipts",
                schema: "partykernel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key_hash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    request_hash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    party_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_party_person_create_receipts", x => x.id);
                    table.ForeignKey(
                        name: "FK_party_person_create_receipts_parties_party_id",
                        column: x => x.party_id,
                        principalSchema: "partykernel",
                        principalTable: "parties",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "party_relationships",
                schema: "partykernel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    relationship_type = table.Column<int>(type: "integer", nullable: false),
                    valid_from = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    valid_to = table.Column<DateTime>(
                        type: "timestamp with time zone",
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
                    table.PrimaryKey("PK_party_relationships", x => x.id);
                    table.ForeignKey(
                        name: "FK_party_relationships_parties_source_party_id",
                        column: x => x.source_party_id,
                        principalSchema: "partykernel",
                        principalTable: "parties",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_party_relationships_parties_target_party_id",
                        column: x => x.target_party_id,
                        principalSchema: "partykernel",
                        principalTable: "parties",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "party_roles",
                schema: "partykernel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_type = table.Column<int>(type: "integer", nullable: false),
                    valid_from = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    valid_to = table.Column<DateTime>(
                        type: "timestamp with time zone",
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
                    table.PrimaryKey("PK_party_roles", x => x.id);
                    table.ForeignKey(
                        name: "FK_party_roles_parties_party_id",
                        column: x => x.party_id,
                        principalSchema: "partykernel",
                        principalTable: "parties",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "contact_point_create_receipts",
                schema: "partykernel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key_hash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    request_hash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    contact_point_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_contact_point_create_receipts", x => x.id);
                    table.ForeignKey(
                        name: "FK_contact_point_create_receipts_contact_points_contact_point_~",
                        column: x => x.contact_point_id,
                        principalSchema: "partykernel",
                        principalTable: "contact_points",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_contact_point_create_receipts_contact_point_id",
                schema: "partykernel",
                table: "contact_point_create_receipts",
                column: "contact_point_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_contact_point_create_receipts_tenant_id_key_hash",
                schema: "partykernel",
                table: "contact_point_create_receipts",
                columns: new[] { "tenant_id", "key_hash" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_contact_points_party_id",
                schema: "partykernel",
                table: "contact_points",
                column: "party_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_contact_points_tenant_id",
                schema: "partykernel",
                table: "contact_points",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_partykernel_InboxMessages_ProcessedOn",
                schema: "partykernel",
                table: "inbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_merge_candidates_duplicate_party_id",
                schema: "partykernel",
                table: "merge_candidates",
                column: "duplicate_party_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_merge_candidates_primary_party_id",
                schema: "partykernel",
                table: "merge_candidates",
                column: "primary_party_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_merge_candidates_tenant_id",
                schema: "partykernel",
                table: "merge_candidates",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_partykernel_OutboxMessages_ProcessedOn",
                schema: "partykernel",
                table: "outbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_parties_tenant_id",
                schema: "partykernel",
                table: "parties",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_party_organization_create_receipts_party_id",
                schema: "partykernel",
                table: "party_organization_create_receipts",
                column: "party_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_party_organization_create_receipts_tenant_id_key_hash",
                schema: "partykernel",
                table: "party_organization_create_receipts",
                columns: new[] { "tenant_id", "key_hash" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_party_organizations_party_id",
                schema: "partykernel",
                table: "party_organizations",
                column: "party_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_party_organizations_tenant_id",
                schema: "partykernel",
                table: "party_organizations",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_party_people_party_id",
                schema: "partykernel",
                table: "party_people",
                column: "party_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_party_people_tenant_id",
                schema: "partykernel",
                table: "party_people",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_party_person_create_receipts_party_id",
                schema: "partykernel",
                table: "party_person_create_receipts",
                column: "party_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_party_person_create_receipts_tenant_id_key_hash",
                schema: "partykernel",
                table: "party_person_create_receipts",
                columns: new[] { "tenant_id", "key_hash" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_party_relationships_source_party_id",
                schema: "partykernel",
                table: "party_relationships",
                column: "source_party_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_party_relationships_target_party_id",
                schema: "partykernel",
                table: "party_relationships",
                column: "target_party_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_party_relationships_tenant_id",
                schema: "partykernel",
                table: "party_relationships",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_party_roles_party_id",
                schema: "partykernel",
                table: "party_roles",
                column: "party_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_party_roles_tenant_id",
                schema: "partykernel",
                table: "party_roles",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_party_tenant_usages_tenant_id",
                schema: "partykernel",
                table: "party_tenant_usages",
                column: "tenant_id",
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "contact_point_create_receipts",
                schema: "partykernel"
            );

            migrationBuilder.DropTable(name: "inbox_messages", schema: "partykernel");

            migrationBuilder.DropTable(name: "merge_candidates", schema: "partykernel");

            migrationBuilder.DropTable(name: "outbox_messages", schema: "partykernel");

            migrationBuilder.DropTable(
                name: "party_organization_create_receipts",
                schema: "partykernel"
            );

            migrationBuilder.DropTable(name: "party_organizations", schema: "partykernel");

            migrationBuilder.DropTable(name: "party_people", schema: "partykernel");

            migrationBuilder.DropTable(name: "party_person_create_receipts", schema: "partykernel");

            migrationBuilder.DropTable(name: "party_relationships", schema: "partykernel");

            migrationBuilder.DropTable(name: "party_roles", schema: "partykernel");

            migrationBuilder.DropTable(name: "party_tenant_usages", schema: "partykernel");

            migrationBuilder.DropTable(name: "contact_points", schema: "partykernel");

            migrationBuilder.DropTable(name: "parties", schema: "partykernel");
        }
    }
}
