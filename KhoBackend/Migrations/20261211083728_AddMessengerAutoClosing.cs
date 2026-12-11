using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KhoBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddMessengerAutoClosing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AutoCreateOrderOnCheckoutIntent",
                table: "FacebookPageConfigs",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "EncryptedAppSecret",
                table: "FacebookPageConfigs",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EncryptedWebhookVerifyToken",
                table: "FacebookPageConfigs",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsMessengerBotEnabled",
                table: "FacebookPageConfigs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MessengerOrderHoldMinutes",
                table: "FacebookPageConfigs",
                type: "int",
                nullable: false,
                defaultValue: 120);

            migrationBuilder.AddColumn<string>(
                name: "MessengerSalesPolicyNote",
                table: "FacebookPageConfigs",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MessengerConversations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SenderPsid = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SenderName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    LinkedCustomerId = table.Column<int>(type: "int", nullable: true),
                    IsBotPausedForHuman = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    LastOrderId = table.Column<int>(type: "int", nullable: true),
                    LastMessageAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessengerConversations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MessengerMessageLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConversationId = table.Column<int>(type: "int", nullable: false),
                    FacebookMid = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Direction = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    MessageText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DetectedIntent = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    CreatedOrderId = table.Column<int>(type: "int", nullable: true),
                    IsSuccess = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ErrorSummary = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessengerMessageLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MessengerMessageLogs_MessengerConversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "MessengerConversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_FacebookPageConfigs_HoldMinutes_Valid",
                table: "FacebookPageConfigs",
                sql: "[MessengerOrderHoldMinutes] >= 5 AND [MessengerOrderHoldMinutes] <= 10080");

            migrationBuilder.CreateIndex(
                name: "IX_MessengerConversations_LastMessageAtUtc",
                table: "MessengerConversations",
                column: "LastMessageAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_MessengerConversations_SenderPsid",
                table: "MessengerConversations",
                column: "SenderPsid",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MessengerMessageLogs_ConversationId_CreatedAtUtc",
                table: "MessengerMessageLogs",
                columns: new[] { "ConversationId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MessengerMessageLogs_FacebookMid",
                table: "MessengerMessageLogs",
                column: "FacebookMid",
                unique: true,
                filter: "[FacebookMid] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MessengerMessageLogs");

            migrationBuilder.DropTable(
                name: "MessengerConversations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FacebookPageConfigs_HoldMinutes_Valid",
                table: "FacebookPageConfigs");

            migrationBuilder.DropColumn(
                name: "AutoCreateOrderOnCheckoutIntent",
                table: "FacebookPageConfigs");

            migrationBuilder.DropColumn(
                name: "EncryptedAppSecret",
                table: "FacebookPageConfigs");

            migrationBuilder.DropColumn(
                name: "EncryptedWebhookVerifyToken",
                table: "FacebookPageConfigs");

            migrationBuilder.DropColumn(
                name: "IsMessengerBotEnabled",
                table: "FacebookPageConfigs");

            migrationBuilder.DropColumn(
                name: "MessengerOrderHoldMinutes",
                table: "FacebookPageConfigs");

            migrationBuilder.DropColumn(
                name: "MessengerSalesPolicyNote",
                table: "FacebookPageConfigs");
        }
    }
}
