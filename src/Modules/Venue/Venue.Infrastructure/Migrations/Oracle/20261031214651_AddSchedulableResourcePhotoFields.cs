using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddSchedulableResourcePhotoFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "I_M_A_G_E__U_R_L",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                type: "VARCHAR2(1000)",
                maxLength: 1000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "P_H_O_T_O__M_E_T_A_D_A_T_A",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                type: "CLOB",
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "I_M_A_G_E__U_R_L",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES"
            );

            migrationBuilder.DropColumn(
                name: "P_H_O_T_O__M_E_T_A_D_A_T_A",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES"
            );
        }
    }
}
