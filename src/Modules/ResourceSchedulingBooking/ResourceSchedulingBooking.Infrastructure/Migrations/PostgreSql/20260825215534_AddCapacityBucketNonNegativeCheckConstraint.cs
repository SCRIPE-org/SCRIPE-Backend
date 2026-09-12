using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceSchedulingBooking.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddCapacityBucketNonNegativeCheckConstraint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_ResourceCapacityBuckets_ConsumedQuantity_NonNegative",
                table: "resource_capacity_buckets",
                sql: "\"consumed_quantity\" >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ResourceCapacityBuckets_ConsumedQuantity_NonNegative",
                table: "resource_capacity_buckets");
        }
    }
}
