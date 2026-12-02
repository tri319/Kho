using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KhoBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddDashboardPerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Orders",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "IX_Products_CategoryId_StockQuantity",
                table: "Products",
                columns: new[] { "CategoryId", "StockQuantity" })
                .Annotation("SqlServer:Include", new[] { "CostPrice" });

            migrationBuilder.CreateIndex(
                name: "IX_Products_ExpiryDate",
                table: "Products",
                column: "ExpiryDate")
                .Annotation("SqlServer:Include", new[] { "StockQuantity", "MinStockLevel" });

            migrationBuilder.CreateIndex(
                name: "IX_Products_StockQuantity_MinStockLevel",
                table: "Products",
                columns: new[] { "StockQuantity", "MinStockLevel" })
                .Annotation("SqlServer:Include", new[] { "Price", "CostPrice", "ExpiryDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_OrderDate_Status",
                table: "Orders",
                columns: new[] { "OrderDate", "Status" })
                .Annotation("SqlServer:Include", new[] { "TotalAmount", "PaidAmount", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_Status_OrderDate",
                table: "Orders",
                columns: new[] { "Status", "OrderDate" })
                .Annotation("SqlServer:Include", new[] { "TotalAmount", "PaidAmount" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Products_CategoryId_StockQuantity",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_ExpiryDate",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_StockQuantity_MinStockLevel",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Orders_OrderDate_Status",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_Status_OrderDate",
                table: "Orders");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Orders",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(32)",
                oldMaxLength: 32);
        }
    }
}
