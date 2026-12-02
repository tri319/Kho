using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KhoBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddStockConcurrencyAndCheckConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                UPDATE [Products] SET [StockQuantity] = 0 WHERE [StockQuantity] < 0;
                UPDATE [OrderItems] SET [Quantity] = 1 WHERE [Quantity] <= 0;
                UPDATE [InventoryTransactions] SET [Quantity] = 1 WHERE [Quantity] = 0 OR ([Type] <> N'ADJUST' AND [Quantity] < 0);
            ");

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Products",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Products_Stock_NonNegative",
                table: "Products",
                sql: "[StockQuantity] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderItems_Quantity_Positive",
                table: "OrderItems",
                sql: "[Quantity] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_InventoryTransactions_Quantity_Valid",
                table: "InventoryTransactions",
                sql: "([Type] = N'ADJUST' AND [Quantity] <> 0) OR ([Type] <> N'ADJUST' AND [Quantity] > 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Products_Stock_NonNegative",
                table: "Products");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderItems_Quantity_Positive",
                table: "OrderItems");

            migrationBuilder.DropCheckConstraint(
                name: "CK_InventoryTransactions_Quantity_Valid",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Products");
        }
    }
}
