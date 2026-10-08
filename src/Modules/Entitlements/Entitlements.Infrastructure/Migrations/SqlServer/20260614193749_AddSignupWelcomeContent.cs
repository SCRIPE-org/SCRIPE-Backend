using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddSignupWelcomeContent type.
    /// </summary>
    public partial class AddSignupWelcomeContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SignupCustomerLogos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AssetUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    IsRealData = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignupCustomerLogos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SignupTrustMarks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LabelEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LabelAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IconKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AssetUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    IsRealData = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignupTrustMarks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SignupWelcomeContents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    HeadlineEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    HeadlineAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SubcopyEn = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SubcopyAr = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CtaLabelEn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CtaLabelAr = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TrustedByCount = table.Column<int>(type: "int", nullable: false),
                    TrustedByLabelEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TrustedByLabelAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignupWelcomeContents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SignupCustomerLogos_IsDeleted",
                table: "SignupCustomerLogos",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_SignupCustomerLogos_Key",
                table: "SignupCustomerLogos",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SignupCustomerLogos_SortOrder",
                table: "SignupCustomerLogos",
                column: "SortOrder");

            migrationBuilder.CreateIndex(
                name: "IX_SignupTrustMarks_IsDeleted",
                table: "SignupTrustMarks",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_SignupTrustMarks_Key",
                table: "SignupTrustMarks",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SignupTrustMarks_SortOrder",
                table: "SignupTrustMarks",
                column: "SortOrder");

            migrationBuilder.CreateIndex(
                name: "IX_SignupWelcomeContents_IsDeleted",
                table: "SignupWelcomeContents",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_SignupWelcomeContents_Key",
                table: "SignupWelcomeContents",
                column: "Key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SignupCustomerLogos");

            migrationBuilder.DropTable(
                name: "SignupTrustMarks");

            migrationBuilder.DropTable(
                name: "SignupWelcomeContents");
        }
    }
}
