using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KhoBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentLedgerAndOrderHoldExpiry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "HoldExpiresAt",
                table: "Orders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReferenceType",
                table: "InventoryTransactions",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OrderPayments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    PaymentMethod = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ReferenceCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CollectedByUserId = table.Column<int>(type: "int", nullable: true),
                    CollectedByUsername = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderPayments", x => x.Id);
                    table.CheckConstraint("CK_OrderPayments_Amount_NonZero", "[Amount] <> 0");
                    table.ForeignKey(
                        name: "FK_OrderPayments_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderPayments_OrderId_CreatedAt",
                table: "OrderPayments",
                columns: new[] { "OrderId", "CreatedAt" });

            migrationBuilder.Sql(@"
                INSERT INTO [OrderPayments] ([OrderId], [Amount], [PaymentMethod], [ReferenceCode], [Note], [CollectedByUserId], [CollectedByUsername], [CreatedAt])
                SELECT
                    o.[Id],
                    o.[PaidAmount],
                    N'Cash',
                    NULL,
                    N'Kết chuyển số dư thanh toán lịch sử khi khởi tạo sổ cái',
                    NULL,
                    LEFT(COALESCE(NULLIF(LTRIM(RTRIM(o.[CreatedByName])), N''), N'Hệ thống'), 150),
                    o.[OrderDate]
                FROM [Orders] o
                WHERE o.[PaidAmount] > 0
                  AND NOT EXISTS (SELECT 1 FROM [OrderPayments] op WHERE op.[OrderId] = o.[Id]);
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderPayments");

            migrationBuilder.DropColumn(
                name: "HoldExpiresAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ReferenceType",
                table: "InventoryTransactions");
        }
    }
}
