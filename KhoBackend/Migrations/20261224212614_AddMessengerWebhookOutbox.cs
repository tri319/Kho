using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KhoBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddMessengerWebhookOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MessengerWebhookEvents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SenderPsid = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    FacebookMid = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    MessageText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsEcho = table.Column<bool>(type: "bit", nullable: false),
                    EchoAppId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false, defaultValue: "Pending"),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    MaxAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    NextAttemptAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LockedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ProcessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessengerWebhookEvents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MessengerWebhookEvents_SenderPsid_Status",
                table: "MessengerWebhookEvents",
                columns: new[] { "SenderPsid", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_MessengerWebhookEvents_Status_NextAttempt_Id",
                table: "MessengerWebhookEvents",
                columns: new[] { "Status", "NextAttemptAtUtc", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MessengerWebhookEvents");
        }
    }
}
