using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KhoBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddFacebookAutoPosting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FacebookPageConfigs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IsAutoPostEnabled = table.Column<bool>(type: "bit", nullable: false),
                    GraphApiVersion = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false, defaultValue: "v22.0"),
                    PageId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PageName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    EncryptedPageAccessToken = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AutoPostTriggerType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "NearExpiryAndNew"),
                    ScheduleHourLocal = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    ScheduleMinuteLocal = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TimeZoneId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, defaultValue: "Asia/Ho_Chi_Minh"),
                    DefaultCallToAction = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, defaultValue: "Inbox ngay hoặc ghé cửa hàng để được tư vấn và giữ hàng!"),
                    LastAutoPostDateLocal = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    LastRunStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    LastRunMessage = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacebookPageConfigs", x => x.Id);
                    table.CheckConstraint("CK_FacebookPageConfigs_ScheduleHour_Valid", "[ScheduleHourLocal] >= 0 AND [ScheduleHourLocal] <= 23");
                    table.CheckConstraint("CK_FacebookPageConfigs_ScheduleMinute_Valid", "[ScheduleMinuteLocal] >= 0 AND [ScheduleMinuteLocal] <= 59");
                });

            migrationBuilder.CreateTable(
                name: "FacebookPostLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProductId = table.Column<int>(type: "int", nullable: true),
                    ProductName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    TriggerType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Caption = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    HasPhoto = table.Column<bool>(type: "bit", nullable: false),
                    FacebookPostId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    IsSuccess = table.Column<bool>(type: "bit", nullable: false),
                    ErrorSummary = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    CreatedByUsername = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacebookPostLogs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FacebookPostLogs_CreatedAtUtc",
                table: "FacebookPostLogs",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_FacebookPostLogs_ProductId_CreatedAtUtc",
                table: "FacebookPostLogs",
                columns: new[] { "ProductId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FacebookPageConfigs");

            migrationBuilder.DropTable(
                name: "FacebookPostLogs");
        }
    }
}
