using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.Migrations
{
    /// <inheritdoc />
    public partial class AddRestaurantDiscountServiceCharge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DiscountAmount",
                table: "RestaurantOrders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "DiscountReason",
                table: "RestaurantOrders",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DiscountType",
                table: "RestaurantOrders",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "None");   // existing orders had no discount

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountValue",
                table: "RestaurantOrders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "FoodAmount",
                table: "RestaurantOrders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "ServiceChargeAccepted",
                table: "RestaurantOrders",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "ServiceChargeAmount",
                table: "RestaurantOrders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ServiceChargePercent",
                table: "RestaurantOrders",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DiscountAmount",
                table: "RestaurantOrders");

            migrationBuilder.DropColumn(
                name: "DiscountReason",
                table: "RestaurantOrders");

            migrationBuilder.DropColumn(
                name: "DiscountType",
                table: "RestaurantOrders");

            migrationBuilder.DropColumn(
                name: "DiscountValue",
                table: "RestaurantOrders");

            migrationBuilder.DropColumn(
                name: "FoodAmount",
                table: "RestaurantOrders");

            migrationBuilder.DropColumn(
                name: "ServiceChargeAccepted",
                table: "RestaurantOrders");

            migrationBuilder.DropColumn(
                name: "ServiceChargeAmount",
                table: "RestaurantOrders");

            migrationBuilder.DropColumn(
                name: "ServiceChargePercent",
                table: "RestaurantOrders");
        }
    }
}
