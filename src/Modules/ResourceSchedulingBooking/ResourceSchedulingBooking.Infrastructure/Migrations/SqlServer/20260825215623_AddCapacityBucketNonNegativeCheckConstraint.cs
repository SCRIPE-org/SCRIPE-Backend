using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceSchedulingBooking.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddCapacityBucketNonNegativeCheckConstraint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_ResourceCapacityBuckets_ConsumedQuantity_NonNegative",
                table: "ResourceCapacityBuckets",
                sql: "[ConsumedQuantity] >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ResourceCapacityBuckets_ConsumedQuantity_NonNegative",
                table: "ResourceCapacityBuckets");
        }
    }
}
