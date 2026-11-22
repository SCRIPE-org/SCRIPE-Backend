using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddGuestAccessRowVersionAndIdempotencyReceipts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S"
            );

            migrationBuilder.DropPrimaryKey(
                name: "PK_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S"
            );

            migrationBuilder.RenameTable(
                name: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                schema: "VENUE",
                newName: "GUEST_RESERVATION_ACCESSES",
                newSchema: "VENUE"
            );

            migrationBuilder.RenameIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_T_O_K_E_N__H_A_S_H",
                schema: "VENUE",
                table: "GUEST_RESERVATION_ACCESSES",
                newName: "IX_GUEST_RESERVATION_ACCESSES_T_O_K_E_N__H_A_S_H"
            );

            migrationBuilder.RenameIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_T_E_N_A_N_T__I_D_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "GUEST_RESERVATION_ACCESSES",
                newName: "IX_GUEST_RESERVATION_ACCESSES_T_E_N_A_N_T__I_D_R_E_S_E_R_V_A_T_I_O_N__I_D"
            );

            migrationBuilder.RenameIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "GUEST_RESERVATION_ACCESSES",
                newName: "IX_GUEST_RESERVATION_ACCESSES_T_E_N_A_N_T__I_D"
            );

            migrationBuilder.RenameIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "GUEST_RESERVATION_ACCESSES",
                newName: "IX_GUEST_RESERVATION_ACCESSES_R_E_S_E_R_V_A_T_I_O_N__I_D"
            );

            migrationBuilder.RenameIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_E_X_P_I_R_E_S__A_T__U_T_C_I_S__R_E_V_O_K_E_D",
                schema: "VENUE",
                table: "GUEST_RESERVATION_ACCESSES",
                newName: "IX_GUEST_RESERVATION_ACCESSES_E_X_P_I_R_E_S__A_T__U_T_C_I_S__R_E_V_O_K_E_D"
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "GUEST_RESERVATION_ACCESSES",
                type: "RAW(2000)",
                nullable: false,
                defaultValue: new byte[0]
            );

            migrationBuilder.AddPrimaryKey(
                name: "PK_GUEST_RESERVATION_ACCESSES",
                schema: "VENUE",
                table: "GUEST_RESERVATION_ACCESSES",
                column: "I_D"
            );

            migrationBuilder.CreateTable(
                name: "I_D_E_M_P_O_T_E_N_C_Y__R_E_C_E_I_P_T_S",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    A_C_T_O_R__K_E_Y = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    O_P_E_R_A_T_I_O_N = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    K_E_Y__H_A_S_H = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    P_A_Y_L_O_A_D__H_A_S_H = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    S_T_A_T_U_S = table.Column<short>(type: "NUMBER(5)", nullable: false),
                    S_N_A_P_S_H_O_T__J_S_O_N = table.Column<string>(type: "CLOB", nullable: true),
                    I_S__E_N_C_R_Y_P_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    C_R_E_A_T_E_D__A_T__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    C_O_M_P_L_E_T_E_D__A_T__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    L_E_A_S_E__E_X_P_I_R_E_S__A_T__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    E_X_P_I_R_E_S__A_T__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_I_D_E_M_P_O_T_E_N_C_Y__R_E_C_E_I_P_T_S", x => x.I_D);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "VENUE",
                table: "I_D_E_M_P_O_T_E_N_C_Y__R_E_C_E_I_P_T_S",
                column: "E_X_P_I_R_E_S__A_T__U_T_C"
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "VENUE",
                table: "I_D_E_M_P_O_T_E_N_C_Y__R_E_C_E_I_P_T_S",
                columns: new[]
                {
                    "T_E_N_A_N_T__I_D",
                    "A_C_T_O_R__K_E_Y",
                    "O_P_E_R_A_T_I_O_N",
                    "K_E_Y__H_A_S_H",
                },
                unique: true
            );

            migrationBuilder.AddForeignKey(
                name: "FK_GUEST_RESERVATION_ACCESSES_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "GUEST_RESERVATION_ACCESSES",
                column: "R_E_S_E_R_V_A_T_I_O_N__I_D",
                principalSchema: "VENUE",
                principalTable: "RESERVATIONS",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GUEST_RESERVATION_ACCESSES_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "GUEST_RESERVATION_ACCESSES"
            );

            migrationBuilder.DropTable(
                name: "I_D_E_M_P_O_T_E_N_C_Y__R_E_C_E_I_P_T_S",
                schema: "VENUE"
            );

            migrationBuilder.DropPrimaryKey(
                name: "PK_GUEST_RESERVATION_ACCESSES",
                schema: "VENUE",
                table: "GUEST_RESERVATION_ACCESSES"
            );

            migrationBuilder.DropColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "GUEST_RESERVATION_ACCESSES"
            );

            migrationBuilder.RenameTable(
                name: "GUEST_RESERVATION_ACCESSES",
                schema: "VENUE",
                newName: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                newSchema: "VENUE"
            );

            migrationBuilder.RenameIndex(
                name: "IX_GUEST_RESERVATION_ACCESSES_T_O_K_E_N__H_A_S_H",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                newName: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_T_O_K_E_N__H_A_S_H"
            );

            migrationBuilder.RenameIndex(
                name: "IX_GUEST_RESERVATION_ACCESSES_T_E_N_A_N_T__I_D_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                newName: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_T_E_N_A_N_T__I_D_R_E_S_E_R_V_A_T_I_O_N__I_D"
            );

            migrationBuilder.RenameIndex(
                name: "IX_GUEST_RESERVATION_ACCESSES_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                newName: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_T_E_N_A_N_T__I_D"
            );

            migrationBuilder.RenameIndex(
                name: "IX_GUEST_RESERVATION_ACCESSES_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                newName: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_R_E_S_E_R_V_A_T_I_O_N__I_D"
            );

            migrationBuilder.RenameIndex(
                name: "IX_GUEST_RESERVATION_ACCESSES_E_X_P_I_R_E_S__A_T__U_T_C_I_S__R_E_V_O_K_E_D",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                newName: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_E_X_P_I_R_E_S__A_T__U_T_C_I_S__R_E_V_O_K_E_D"
            );

            migrationBuilder.AddPrimaryKey(
                name: "PK_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                column: "I_D"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                column: "R_E_S_E_R_V_A_T_I_O_N__I_D",
                principalSchema: "VENUE",
                principalTable: "RESERVATIONS",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict
            );
        }
    }
}
