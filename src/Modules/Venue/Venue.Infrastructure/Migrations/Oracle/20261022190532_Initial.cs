using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "VENUE");

            migrationBuilder.CreateTable(
                name: "BOOKING_IDEMPOTENCY_RECORDS",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    O_P_E_R_A_T_I_O_N__N_A_M_E = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    K_E_Y = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    I_S__S_U_C_C_E_S_S = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    V_A_L_U_E__J_S_O_N = table.Column<string>(type: "CLOB", nullable: true),
                    V_A_L_U_E__T_Y_P_E__N_A_M_E = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    E_R_R_O_R__C_O_D_E = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    E_R_R_O_R__M_E_S_S_A_G_E = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    E_R_R_O_R__T_Y_P_E = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BOOKING_IDEMPOTENCY_RECORDS", x => x.I_D);
                }
            );

            migrationBuilder.CreateTable(
                name: "I_N_B_O_X__M_E_S_S_A_G_E_S",
                schema: "VENUE",
                columns: table => new
                {
                    E_V_E_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    H_A_N_D_L_E_R__N_A_M_E = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    P_R_O_C_E_S_S_E_D__O_N = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_I_N_B_O_X__M_E_S_S_A_G_E_S",
                        x => new { x.E_V_E_N_T__I_D, x.H_A_N_D_L_E_R__N_A_M_E }
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "O_U_T_B_O_X__M_E_S_S_A_G_E_S",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_Y_P_E = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    C_O_N_T_E_N_T = table.Column<string>(type: "CLOB", nullable: false),
                    O_C_C_U_R_R_E_D__O_N = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    P_R_O_C_E_S_S_E_D__O_N = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    R_E_T_R_Y__C_O_U_N_T = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    E_R_R_O_R = table.Column<string>(type: "CLOB", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_O_U_T_B_O_X__M_E_S_S_A_G_E_S", x => x.I_D);
                }
            );

            migrationBuilder.CreateTable(
                name: "SCHEDULABLE_RESOURCES",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                    N_A_M_E = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    D_E_S_C_R_I_P_T_I_O_N = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    P_A_R_E_N_T__S_C_H_E_D_U_L_A_B_L_E__R_E_S_O_U_R_C_E__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: true
                    ),
                    I_S__C_O_M_P_O_S_I_T_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    N_A_M_E_D__U_N_I_T__L_A_B_E_L = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    U_N_I_T__C_O_U_N_T = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CAPACITY__ALLOCATION_MODE = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: true
                    ),
                    CAPACITY__MAX_CONCURRENT_USAGE = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: true
                    ),
                    CAPACITY__OVERBOOKING_ALLOWED = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: true
                    ),
                    SLOT_POLICY__SLOT_DURATION_MINUTES = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: true
                    ),
                    SLOT_POLICY__START_INCREMENT_MINUTES = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: true
                    ),
                    SLOT_POLICY__TIME_ZONE_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SLOT_POLICY__ALLOW_MULTI_SLOT = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: true
                    ),
                    P_U_B_L_I_C_A_T_I_O_N__S_T_A_T_U_S = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false
                    ),
                    P_U_B_L_I_S_H_E_D__A_T__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    A_R_C_H_I_V_E_D__A_T__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SCHEDULABLE_RESOURCES", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_SCHEDULABLE_RESOURCES_SCHEDULABLE_RESOURCES_P_A_R_E_N_T__S_C_H_E_D_U_L_A_B_L_E__R_E_S_O_U_R_C_E__I_D",
                        column: x => x.P_A_R_E_N_T__S_C_H_E_D_U_L_A_B_L_E__R_E_S_O_U_R_C_E__I_D,
                        principalSchema: "VENUE",
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "VENUE_PROFILES",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    S_I_T_E__I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    C_O_D_E = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    N_A_M_E = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    D_E_S_C_R_I_P_T_I_O_N = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    E_N_A_B_L_E__G_U_E_S_T__E_X_P_E_R_I_E_N_C_E = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    E_X_P_O_S_E__C_A_N_C_E_L_L_A_T_I_O_N__T_O__G_U_E_S_T_S = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VENUE_PROFILES", x => x.I_D);
                }
            );

            migrationBuilder.CreateTable(
                name: "AVAILABILITY_CALENDARS",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_E_S_O_U_R_C_E__I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_I_M_E__Z_O_N_E__I_D = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    E_F_F_E_C_T_I_V_E__F_R_O_M = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    E_F_F_E_C_T_I_V_E__T_O = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    S_T_A_T_U_S = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    V_E_R_S_I_O_N = table.Column<long>(
                        type: "NUMBER(19)",
                        nullable: false,
                        defaultValue: 1L
                    ),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AVAILABILITY_CALENDARS", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_AVAILABILITY_CALENDARS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                        column: x => x.R_E_S_O_U_R_C_E__I_D,
                        principalSchema: "VENUE",
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AVAILABILITY_EXCEPTIONS",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_E_S_O_U_R_C_E__I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    S_T_A_R_T__U_T_C = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    E_N_D__U_T_C = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    T_I_M_E__Z_O_N_E__I_D = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    M_O_D_E = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    R_E_A_S_O_N = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    P_R_I_O_R_I_T_Y = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    S_O_U_R_C_E = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AVAILABILITY_EXCEPTIONS", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_AVAILABILITY_EXCEPTIONS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                        column: x => x.R_E_S_O_U_R_C_E__I_D,
                        principalSchema: "VENUE",
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "BLACKOUTS",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_E_S_O_U_R_C_E__I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    S_T_A_R_T__U_T_C = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    E_N_D__U_T_C = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    T_I_M_E__Z_O_N_E__I_D = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    H_A_R_D__B_L_O_C_K = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    V_E_R_S_I_O_N = table.Column<long>(
                        type: "NUMBER(19)",
                        nullable: false,
                        defaultValue: 1L
                    ),
                    R_E_A_S_O_N = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BLACKOUTS", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_BLACKOUTS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                        column: x => x.R_E_S_O_U_R_C_E__I_D,
                        principalSchema: "VENUE",
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "MAINTENANCE_BLOCKS",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_E_S_O_U_R_C_E__I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    S_T_A_R_T__U_T_C = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    E_N_D__U_T_C = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    T_I_M_E__Z_O_N_E__I_D = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    H_A_R_D__B_L_O_C_K = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    V_E_R_S_I_O_N = table.Column<long>(
                        type: "NUMBER(19)",
                        nullable: false,
                        defaultValue: 1L
                    ),
                    R_E_A_S_O_N = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MAINTENANCE_BLOCKS", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_MAINTENANCE_BLOCKS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                        column: x => x.R_E_S_O_U_R_C_E__I_D,
                        principalSchema: "VENUE",
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "RESERVATIONS",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_E_S_E_R_V_A_T_I_O_N__N_U_M_B_E_R = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    S_T_A_T_U_S = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    R_E_S_O_U_R_C_E__I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    R_E_Q_U_E_S_T_E_D__S_T_A_R_T__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    R_E_Q_U_E_S_T_E_D__E_N_D__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    Q_U_A_N_T_I_T_Y = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    C_U_S_T_O_M_E_R__P_A_R_T_Y__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                    B_O_O_K_E_R__P_A_R_T_Y__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                    P_A_Y_E_R__P_A_R_T_Y__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                    P_R_I_C_E__S_N_A_P_S_H_O_T__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: true
                    ),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RESERVATIONS", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_RESERVATIONS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                        column: x => x.R_E_S_O_U_R_C_E__I_D,
                        principalSchema: "VENUE",
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "RESOURCE_CAPACITY_BUCKETS",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_E_S_O_U_R_C_E__I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    B_U_C_K_E_T__S_T_A_R_T__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    C_O_N_S_U_M_E_D__Q_U_A_N_T_I_T_Y = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false
                    ),
                    V_E_R_S_I_O_N = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    U_P_D_A_T_E_D__A_T__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RESOURCE_CAPACITY_BUCKETS", x => x.I_D);
                    table.CheckConstraint(
                        "CK_ResourceCapacityBuckets_ConsumedQuantity_NonNegative",
                        "\"CONSUMED_QUANTITY\" >= 0"
                    );
                    table.ForeignKey(
                        name: "FK_RESOURCE_CAPACITY_BUCKETS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                        column: x => x.R_E_S_O_U_R_C_E__I_D,
                        principalSchema: "VENUE",
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "FACILITIES",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    V_E_N_U_E__P_R_O_F_I_L_E__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                    C_O_D_E = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    N_A_M_E = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    D_E_S_C_R_I_P_T_I_O_N = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FACILITIES", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_FACILITIES_VENUE_PROFILES_V_E_N_U_E__P_R_O_F_I_L_E__I_D",
                        column: x => x.V_E_N_U_E__P_R_O_F_I_L_E__I_D,
                        principalSchema: "VENUE",
                        principalTable: "VENUE_PROFILES",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AVAILABILITY_WINDOWS",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_E_S_O_U_R_C_E__I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    A_V_A_I_L_A_B_I_L_I_T_Y__C_A_L_E_N_D_A_R__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                    D_A_Y__O_F__W_E_E_K = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    S_T_A_R_T__L_O_C_A_L = table.Column<string>(
                        type: "NVARCHAR2(48)",
                        nullable: false
                    ),
                    E_N_D__L_O_C_A_L = table.Column<string>(type: "NVARCHAR2(48)", nullable: false),
                    C_A_P_A_C_I_T_Y__O_V_E_R_R_I_D_E = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: true
                    ),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AVAILABILITY_WINDOWS", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_AVAILABILITY_WINDOWS_AVAILABILITY_CALENDARS_A_V_A_I_L_A_B_I_L_I_T_Y__C_A_L_E_N_D_A_R__I_D",
                        column: x => x.A_V_A_I_L_A_B_I_L_I_T_Y__C_A_L_E_N_D_A_R__I_D,
                        principalSchema: "VENUE",
                        principalTable: "AVAILABILITY_CALENDARS",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_AVAILABILITY_WINDOWS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                        column: x => x.R_E_S_O_U_R_C_E__I_D,
                        principalSchema: "VENUE",
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "BOOKING_REQUESTS",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_E_S_E_R_V_A_T_I_O_N__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BOOKING_REQUESTS", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_BOOKING_REQUESTS_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                        column: x => x.R_E_S_E_R_V_A_T_I_O_N__I_D,
                        principalSchema: "VENUE",
                        principalTable: "RESERVATIONS",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "BOOKING_STATUS_HISTORIES",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_E_S_E_R_V_A_T_I_O_N__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                    F_R_O_M__S_T_A_T_U_S = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    T_O__S_T_A_T_U_S = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    T_R_A_N_S_I_T_I_O_N__C_O_D_E = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    A_C_T_O_R__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    A_C_T_O_R__T_Y_P_E = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    G_U_E_S_T__A_C_C_E_S_S__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: true
                    ),
                    R_E_A_S_O_N = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    C_O_R_R_E_L_A_T_I_O_N__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BOOKING_STATUS_HISTORIES", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_BOOKING_STATUS_HISTORIES_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                        column: x => x.R_E_S_E_R_V_A_T_I_O_N__I_D,
                        principalSchema: "VENUE",
                        principalTable: "RESERVATIONS",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_E_S_E_R_V_A_T_I_O_N__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                    T_O_K_E_N__H_A_S_H = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    E_X_P_I_R_E_S__A_T__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    I_S__R_E_V_O_K_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    R_E_V_O_K_E_D__A_T__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    R_E_V_O_K_E_D__R_E_A_S_O_N = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    A_L_L_O_W_E_D__A_C_T_I_O_N_S = table.Column<string>(
                        type: "VARCHAR2(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    L_A_S_T__A_C_C_E_S_S_E_D__A_T__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    A_C_C_E_S_S__C_O_U_N_T = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                        x => x.I_D
                    );
                    table.ForeignKey(
                        name: "FK_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                        column: x => x.R_E_S_E_R_V_A_T_I_O_N__I_D,
                        principalSchema: "VENUE",
                        principalTable: "RESERVATIONS",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "FACILITY_RESOURCE_PROFILES",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    F_A_C_I_L_I_T_Y__I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    C_O_D_E = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    N_A_M_E = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    D_E_S_C_R_I_P_T_I_O_N = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    R_E_S_O_U_R_C_E__K_I_N_D__C_O_D_E = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    OPERATING_POLICY__TIME_ZONE_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    OPERATING_POLICY__DAYS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    OPERATING_POLICY__OPENS_AT = table.Column<string>(
                        type: "NVARCHAR2(48)",
                        nullable: true
                    ),
                    OPERATING_POLICY__CLOSES_AT = table.Column<string>(
                        type: "NVARCHAR2(48)",
                        nullable: true
                    ),
                    OPERATING_POLICY__SETUP_BUFFER_MINUTES = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: true
                    ),
                    OPERATING_POLICY__CLEANUP_BUFFER_MINUTES = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: true
                    ),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FACILITY_RESOURCE_PROFILES", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_FACILITY_RESOURCE_PROFILES_FACILITIES_F_A_C_I_L_I_T_Y__I_D",
                        column: x => x.F_A_C_I_L_I_T_Y__I_D,
                        principalSchema: "VENUE",
                        principalTable: "FACILITIES",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "BOOKING_HOLDS",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_E_S_E_R_V_A_T_I_O_N__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                    B_O_O_K_I_N_G__R_E_Q_U_E_S_T__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: true
                    ),
                    I_D_E_M_P_O_T_E_N_C_Y__K_E_Y = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    S_T_A_T_U_S = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    E_X_P_I_R_E_S__A_T__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BOOKING_HOLDS", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_BOOKING_HOLDS_BOOKING_REQUESTS_B_O_O_K_I_N_G__R_E_Q_U_E_S_T__I_D",
                        column: x => x.B_O_O_K_I_N_G__R_E_Q_U_E_S_T__I_D,
                        principalSchema: "VENUE",
                        principalTable: "BOOKING_REQUESTS",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_BOOKING_HOLDS_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                        column: x => x.R_E_S_E_R_V_A_T_I_O_N__I_D,
                        principalSchema: "VENUE",
                        principalTable: "RESERVATIONS",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "FacilityResourceUsageType",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table
                        .Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    C_O_D_E = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    L_A_B_E_L = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacilityResourceUsageType", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_FacilityResourceUsageType_FACILITY_RESOURCE_PROFILES_F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D",
                        column: x => x.F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D,
                        principalSchema: "VENUE",
                        principalTable: "FACILITY_RESOURCE_PROFILES",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CAPACITY_LEDGER_ENTRIES",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_E_S_O_U_R_C_E__I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    R_E_S_E_R_V_A_T_I_O_N__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                    B_O_O_K_I_N_G__H_O_L_D__I_D = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: true
                    ),
                    B_U_C_K_E_T__S_T_A_R_T__U_T_C = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    D_E_L_T_A__Q_U_A_N_T_I_T_Y = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false
                    ),
                    R_E_A_S_O_N = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    R_O_W__V_E_R_S_I_O_N = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CAPACITY_LEDGER_ENTRIES", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_CAPACITY_LEDGER_ENTRIES_BOOKING_HOLDS_B_O_O_K_I_N_G__H_O_L_D__I_D",
                        column: x => x.B_O_O_K_I_N_G__H_O_L_D__I_D,
                        principalSchema: "VENUE",
                        principalTable: "BOOKING_HOLDS",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_CAPACITY_LEDGER_ENTRIES_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                        column: x => x.R_E_S_E_R_V_A_T_I_O_N__I_D,
                        principalSchema: "VENUE",
                        principalTable: "RESERVATIONS",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_CAPACITY_LEDGER_ENTRIES_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                        column: x => x.R_E_S_O_U_R_C_E__I_D,
                        principalSchema: "VENUE",
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_CALENDARS_R_E_S_O_U_R_C_E__I_D_E_F_F_E_C_T_I_V_E__F_R_O_M_E_F_F_E_C_T_I_V_E__T_O_S_T_A_T_U_S",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                columns: new[]
                {
                    "R_E_S_O_U_R_C_E__I_D",
                    "E_F_F_E_C_T_I_V_E__F_R_O_M",
                    "E_F_F_E_C_T_I_V_E__T_O",
                    "S_T_A_T_U_S",
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_CALENDARS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_EXCEPTIONS_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                column: "R_E_S_O_U_R_C_E__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_EXCEPTIONS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_EXCEPTIONS_T_E_N_A_N_T__I_D_R_E_S_O_U_R_C_E__I_D_S_T_A_R_T__U_T_C_E_N_D__U_T_C",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                columns: new[]
                {
                    "T_E_N_A_N_T__I_D",
                    "R_E_S_O_U_R_C_E__I_D",
                    "S_T_A_R_T__U_T_C",
                    "E_N_D__U_T_C",
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_WINDOWS_A_V_A_I_L_A_B_I_L_I_T_Y__C_A_L_E_N_D_A_R__I_D",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                column: "A_V_A_I_L_A_B_I_L_I_T_Y__C_A_L_E_N_D_A_R__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_WINDOWS_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                column: "R_E_S_O_U_R_C_E__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_WINDOWS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BLACKOUTS_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "BLACKOUTS",
                column: "R_E_S_O_U_R_C_E__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BLACKOUTS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "BLACKOUTS",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BLACKOUTS_T_E_N_A_N_T__I_D_R_E_S_O_U_R_C_E__I_D_S_T_A_R_T__U_T_C_E_N_D__U_T_C",
                schema: "VENUE",
                table: "BLACKOUTS",
                columns: new[]
                {
                    "T_E_N_A_N_T__I_D",
                    "R_E_S_O_U_R_C_E__I_D",
                    "S_T_A_R_T__U_T_C",
                    "E_N_D__U_T_C",
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_HOLDS_B_O_O_K_I_N_G__R_E_Q_U_E_S_T__I_D",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                column: "B_O_O_K_I_N_G__R_E_Q_U_E_S_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_HOLDS_E_X_P_I_R_E_S__A_T__U_T_C_S_T_A_T_U_S",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                columns: new[] { "E_X_P_I_R_E_S__A_T__U_T_C", "S_T_A_T_U_S" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_HOLDS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                column: "R_E_S_E_R_V_A_T_I_O_N__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_HOLDS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_HOLDS_T_E_N_A_N_T__I_D_I_D_E_M_P_O_T_E_N_C_Y__K_E_Y",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                columns: new[] { "T_E_N_A_N_T__I_D", "I_D_E_M_P_O_T_E_N_C_Y__K_E_Y" },
                unique: true,
                filter: "\"T_E_N_A_N_T__I_D\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_IDEMPOTENCY_RECORDS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_IDEMPOTENCY_RECORDS_T_E_N_A_N_T__I_D_O_P_E_R_A_T_I_O_N__N_A_M_E_K_E_Y",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                columns: new[] { "T_E_N_A_N_T__I_D", "O_P_E_R_A_T_I_O_N__N_A_M_E", "K_E_Y" },
                unique: true,
                filter: "\"T_E_N_A_N_T__I_D\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_REQUESTS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                column: "R_E_S_E_R_V_A_T_I_O_N__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_REQUESTS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_STATUS_HISTORIES_R_E_S_E_R_V_A_T_I_O_N__I_D_C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                columns: new[] { "R_E_S_E_R_V_A_T_I_O_N__I_D", "C_R_E_A_T_E_D__A_T" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_STATUS_HISTORIES_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_B_O_O_K_I_N_G__H_O_L_D__I_D",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                column: "B_O_O_K_I_N_G__H_O_L_D__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                column: "R_E_S_E_R_V_A_T_I_O_N__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_R_E_S_O_U_R_C_E__I_D_B_U_C_K_E_T__S_T_A_R_T__U_T_C_C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                columns: new[]
                {
                    "R_E_S_O_U_R_C_E__I_D",
                    "B_U_C_K_E_T__S_T_A_R_T__U_T_C",
                    "C_R_E_A_T_E_D__A_T",
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FACILITIES_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "FACILITIES",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FACILITIES_V_E_N_U_E__P_R_O_F_I_L_E__I_D_C_O_D_E",
                schema: "VENUE",
                table: "FACILITIES",
                columns: new[] { "V_E_N_U_E__P_R_O_F_I_L_E__I_D", "C_O_D_E" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_FACILITY_RESOURCE_PROFILES_F_A_C_I_L_I_T_Y__I_D_C_O_D_E",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                columns: new[] { "F_A_C_I_L_I_T_Y__I_D", "C_O_D_E" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_FACILITY_RESOURCE_PROFILES_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FacilityResourceUsageType_F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D_C_O_D_E",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                columns: new[]
                {
                    "F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D",
                    "C_O_D_E",
                },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_E_X_P_I_R_E_S__A_T__U_T_C_I_S__R_E_V_O_K_E_D",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                columns: new[] { "E_X_P_I_R_E_S__A_T__U_T_C", "I_S__R_E_V_O_K_E_D" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                column: "R_E_S_E_R_V_A_T_I_O_N__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_T_E_N_A_N_T__I_D_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                columns: new[] { "T_E_N_A_N_T__I_D", "R_E_S_E_R_V_A_T_I_O_N__I_D" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_T_O_K_E_N__H_A_S_H",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                column: "T_O_K_E_N__H_A_S_H",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_VENUE_InboxMessages_ProcessedOn",
                schema: "VENUE",
                table: "I_N_B_O_X__M_E_S_S_A_G_E_S",
                column: "P_R_O_C_E_S_S_E_D__O_N"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MAINTENANCE_BLOCKS_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                column: "R_E_S_O_U_R_C_E__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MAINTENANCE_BLOCKS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MAINTENANCE_BLOCKS_T_E_N_A_N_T__I_D_R_E_S_O_U_R_C_E__I_D_S_T_A_R_T__U_T_C_E_N_D__U_T_C",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                columns: new[]
                {
                    "T_E_N_A_N_T__I_D",
                    "R_E_S_O_U_R_C_E__I_D",
                    "S_T_A_R_T__U_T_C",
                    "E_N_D__U_T_C",
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_VENUE_OutboxMessages_ProcessedOn",
                schema: "VENUE",
                table: "O_U_T_B_O_X__M_E_S_S_A_G_E_S",
                column: "P_R_O_C_E_S_S_E_D__O_N"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RESERVATIONS_C_U_S_T_O_M_E_R__P_A_R_T_Y__I_D",
                schema: "VENUE",
                table: "RESERVATIONS",
                column: "C_U_S_T_O_M_E_R__P_A_R_T_Y__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RESERVATIONS_R_E_S_O_U_R_C_E__I_D_S_T_A_T_U_S_R_E_Q_U_E_S_T_E_D__S_T_A_R_T__U_T_C_R_E_Q_U_E_S_T_E_D__E_N_D__U_T_C",
                schema: "VENUE",
                table: "RESERVATIONS",
                columns: new[]
                {
                    "R_E_S_O_U_R_C_E__I_D",
                    "S_T_A_T_U_S",
                    "R_E_Q_U_E_S_T_E_D__S_T_A_R_T__U_T_C",
                    "R_E_Q_U_E_S_T_E_D__E_N_D__U_T_C",
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RESERVATIONS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "RESERVATIONS",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RESERVATIONS_T_E_N_A_N_T__I_D_R_E_S_E_R_V_A_T_I_O_N__N_U_M_B_E_R",
                schema: "VENUE",
                table: "RESERVATIONS",
                columns: new[] { "T_E_N_A_N_T__I_D", "R_E_S_E_R_V_A_T_I_O_N__N_U_M_B_E_R" },
                unique: true,
                filter: "\"T_E_N_A_N_T__I_D\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RESERVATIONS_T_E_N_A_N_T__I_D_S_T_A_T_U_S",
                schema: "VENUE",
                table: "RESERVATIONS",
                columns: new[] { "T_E_N_A_N_T__I_D", "S_T_A_T_U_S" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_CAPACITY_BUCKETS_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                column: "R_E_S_O_U_R_C_E__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_CAPACITY_BUCKETS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_CAPACITY_BUCKETS_T_E_N_A_N_T__I_D_R_E_S_O_U_R_C_E__I_D_B_U_C_K_E_T__S_T_A_R_T__U_T_C",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                columns: new[]
                {
                    "T_E_N_A_N_T__I_D",
                    "R_E_S_O_U_R_C_E__I_D",
                    "B_U_C_K_E_T__S_T_A_R_T__U_T_C",
                },
                unique: true,
                filter: "\"T_E_N_A_N_T__I_D\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SCHEDULABLE_RESOURCES_F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                column: "F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SCHEDULABLE_RESOURCES_P_A_R_E_N_T__S_C_H_E_D_U_L_A_B_L_E__R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                column: "P_A_R_E_N_T__S_C_H_E_D_U_L_A_B_L_E__R_E_S_O_U_R_C_E__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SCHEDULABLE_RESOURCES_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_VENUE_PROFILES_S_I_T_E__I_D",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                column: "S_I_T_E__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_VENUE_PROFILES_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                column: "T_E_N_A_N_T__I_D"
            );

            migrationBuilder.CreateIndex(
                name: "IX_VENUE_PROFILES_T_E_N_A_N_T__I_D_C_O_D_E",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                columns: new[] { "T_E_N_A_N_T__I_D", "C_O_D_E" },
                unique: true,
                filter: "\"T_E_N_A_N_T__I_D\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_VENUE_PROFILES_T_E_N_A_N_T__I_D_N_A_M_E",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                columns: new[] { "T_E_N_A_N_T__I_D", "N_A_M_E" },
                unique: true,
                filter: "\"T_E_N_A_N_T__I_D\" IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AVAILABILITY_EXCEPTIONS", schema: "VENUE");

            migrationBuilder.DropTable(name: "AVAILABILITY_WINDOWS", schema: "VENUE");

            migrationBuilder.DropTable(name: "BLACKOUTS", schema: "VENUE");

            migrationBuilder.DropTable(name: "BOOKING_IDEMPOTENCY_RECORDS", schema: "VENUE");

            migrationBuilder.DropTable(name: "BOOKING_STATUS_HISTORIES", schema: "VENUE");

            migrationBuilder.DropTable(name: "CAPACITY_LEDGER_ENTRIES", schema: "VENUE");

            migrationBuilder.DropTable(name: "FacilityResourceUsageType", schema: "VENUE");

            migrationBuilder.DropTable(
                name: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                schema: "VENUE"
            );

            migrationBuilder.DropTable(name: "I_N_B_O_X__M_E_S_S_A_G_E_S", schema: "VENUE");

            migrationBuilder.DropTable(name: "MAINTENANCE_BLOCKS", schema: "VENUE");

            migrationBuilder.DropTable(name: "O_U_T_B_O_X__M_E_S_S_A_G_E_S", schema: "VENUE");

            migrationBuilder.DropTable(name: "RESOURCE_CAPACITY_BUCKETS", schema: "VENUE");

            migrationBuilder.DropTable(name: "AVAILABILITY_CALENDARS", schema: "VENUE");

            migrationBuilder.DropTable(name: "BOOKING_HOLDS", schema: "VENUE");

            migrationBuilder.DropTable(name: "FACILITY_RESOURCE_PROFILES", schema: "VENUE");

            migrationBuilder.DropTable(name: "BOOKING_REQUESTS", schema: "VENUE");

            migrationBuilder.DropTable(name: "FACILITIES", schema: "VENUE");

            migrationBuilder.DropTable(name: "RESERVATIONS", schema: "VENUE");

            migrationBuilder.DropTable(name: "VENUE_PROFILES", schema: "VENUE");

            migrationBuilder.DropTable(name: "SCHEDULABLE_RESOURCES", schema: "VENUE");
        }
    }
}
