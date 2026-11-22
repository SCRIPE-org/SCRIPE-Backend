using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PartyLookupSearchTerms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PartyLookupSearchTerms",
                schema: "partykernel",
                columns: table => new
                {
                    party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    field_key = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    profile_version = table.Column<int>(type: "integer", nullable: false),
                    term = table.Column<string>(
                        type: "character varying(12)",
                        maxLength: 12,
                        nullable: false
                    ),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    party_type = table.Column<int>(type: "integer", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_PartyLookupSearchTerms",
                        x => new
                        {
                            x.party_id,
                            x.field_key,
                            x.profile_version,
                            x.term,
                        }
                    );
                    table.ForeignKey(
                        name: "FK_PartyLookupSearchTerms_parties_party_id",
                        column: x => x.party_id,
                        principalSchema: "partykernel",
                        principalTable: "parties",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PartyLookupSearchTerms_tenant_id_party_type_profile_version~",
                schema: "partykernel",
                table: "PartyLookupSearchTerms",
                columns: new[]
                {
                    "tenant_id",
                    "party_type",
                    "profile_version",
                    "field_key",
                    "term",
                    "party_id",
                }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PartyLookupSearchTerms", schema: "partykernel");
        }
    }
}
