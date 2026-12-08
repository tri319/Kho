using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KhoBackend.Migrations
{
    /// <inheritdoc />
    public partial class AddAutomatedEmailReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EmailReportConfigs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    SmtpHost = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, defaultValue: "smtp.gmail.com"),
                    SmtpPort = table.Column<int>(type: "int", nullable: false, defaultValue: 587),
                    UseSsl = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    SenderEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    SenderName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, defaultValue: "KhoXR Báo Cáo Tự Động"),
                    EncryptedAppPassword = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RecipientEmails = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ScheduleFrequency = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "Daily"),
                    SendHourLocal = table.Column<int>(type: "int", nullable: false, defaultValue: 21),
                    SendMinuteLocal = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TimeZoneId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, defaultValue: "Asia/Ho_Chi_Minh"),
                    IncludeAiExecutiveSummary = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    LastSentDateLocal = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    LastSentAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastRunStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    LastRunMessage = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmailReportConfigs", x => x.Id);
                    table.CheckConstraint("CK_EmailReportConfigs_SendHour_Valid", "[SendHourLocal] >= 0 AND [SendHourLocal] <= 23");
                    table.CheckConstraint("CK_EmailReportConfigs_SendMinute_Valid", "[SendMinuteLocal] >= 0 AND [SendMinuteLocal] <= 59");
                    table.CheckConstraint("CK_EmailReportConfigs_SmtpPort_Valid", "[SmtpPort] > 0 AND [SmtpPort] <= 65535");
                });

            migrationBuilder.CreateTable(
                name: "EmailReportLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TriggerType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Recipients = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    UsedAiSummary = table.Column<bool>(type: "bit", nullable: false),
                    IsSuccess = table.Column<bool>(type: "bit", nullable: false),
                    ErrorSummary = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmailReportLogs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmailReportLogs_CreatedAtUtc",
                table: "EmailReportLogs",
                column: "CreatedAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmailReportConfigs");

            migrationBuilder.DropTable(
                name: "EmailReportLogs");
        }
    }
}
