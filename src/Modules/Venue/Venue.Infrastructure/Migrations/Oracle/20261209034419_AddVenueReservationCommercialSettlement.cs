using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddVenueReservationCommercialSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "E_X_T_E_R_N_A_L__S_E_T_T_L_E_M_E_N_T__C_O_N_F_I_R_M_E_D__A_T__U_T_C",
                schema: "VENUE",
                table: "RESERVATIONS",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "E_X_T_E_R_N_A_L__S_E_T_T_L_E_M_E_N_T__C_O_N_F_I_R_M_E_D__B_Y__A_C_T_O_R__I_D",
                schema: "VENUE",
                table: "RESERVATIONS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "E_X_T_E_R_N_A_L__S_E_T_T_L_E_M_E_N_T__R_E_F_E_R_E_N_C_E",
                schema: "VENUE",
                table: "RESERVATIONS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "E_X_T_E_R_N_A_L__S_E_T_T_L_E_M_E_N_T__S_T_A_T_U_S",
                schema: "VENUE",
                table: "RESERVATIONS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<int>(
                name: "S_E_T_T_L_E_M_E_N_T__M_O_D_E",
                schema: "VENUE",
                table: "RESERVATIONS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "E_X_T_E_R_N_A_L__S_E_T_T_L_E_M_E_N_T__C_O_N_F_I_R_M_E_D__A_T__U_T_C",
                schema: "VENUE",
                table: "RESERVATIONS"
            );

            migrationBuilder.DropColumn(
                name: "E_X_T_E_R_N_A_L__S_E_T_T_L_E_M_E_N_T__C_O_N_F_I_R_M_E_D__B_Y__A_C_T_O_R__I_D",
                schema: "VENUE",
                table: "RESERVATIONS"
            );

            migrationBuilder.DropColumn(
                name: "E_X_T_E_R_N_A_L__S_E_T_T_L_E_M_E_N_T__R_E_F_E_R_E_N_C_E",
                schema: "VENUE",
                table: "RESERVATIONS"
            );

            migrationBuilder.DropColumn(
                name: "E_X_T_E_R_N_A_L__S_E_T_T_L_E_M_E_N_T__S_T_A_T_U_S",
                schema: "VENUE",
                table: "RESERVATIONS"
            );

            migrationBuilder.DropColumn(
                name: "S_E_T_T_L_E_M_E_N_T__M_O_D_E",
                schema: "VENUE",
                table: "RESERVATIONS"
            );
        }
    }
}
