using System.Text;
using KhoBackend.Data;
using KhoBackend.DTOs.Chat;
using KhoBackend.Helpers;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Copilot.Modules
{
    internal static class SecurityAuditCopilotModule
    {
        public static async Task<CopilotContextResult> BuildSecurityAuditAsync(
            AppDbContext context,
            DateTime? fromUtc,
            DateTime? toUtc,
            bool anonymizePii)
        {
            var logQuery = context.AuditLogs.AsNoTracking().AsQueryable();
            if (fromUtc.HasValue) logQuery = logQuery.Where(l => l.CreatedAt >= fromUtc.Value);
            if (toUtc.HasValue) logQuery = logQuery.Where(l => l.CreatedAt < toUtc.Value);

            var logs = await logQuery.OrderByDescending(l => l.CreatedAt).Take(120).ToListAsync();
            var users = await context.Users.AsNoTracking()
                .Select(u => new { u.Id, u.Name, u.Email, u.Role, u.CreatedAt })
                .ToListAsync();
            var adminCount = users.Count(u => string.Equals(u.Role, "Admin", StringComparison.OrdinalIgnoreCase));

            var cancelledOrdersQuery = context.Orders.AsNoTracking().Where(o => o.Status == "CANCELLED");
            if (fromUtc.HasValue) cancelledOrdersQuery = cancelledOrdersQuery.Where(o => o.OrderDate >= fromUtc.Value);
            if (toUtc.HasValue) cancelledOrdersQuery = cancelledOrdersQuery.Where(o => o.OrderDate < toUtc.Value);
            var cancelledCount = await cancelledOrdersQuery.CountAsync();

            var negAdjustQuery = context.InventoryTransactions.AsNoTracking()
                .Where(t => t.Type == "ADJUST" && t.Quantity < 0);
            if (fromUtc.HasValue) negAdjustQuery = negAdjustQuery.Where(t => t.TransactionDate >= fromUtc.Value);
            if (toUtc.HasValue) negAdjustQuery = negAdjustQuery.Where(t => t.TransactionDate < toUtc.Value);
            var negAdjustCount = await negAdjustQuery.CountAsync();

            var nightLogs = logs.Where(l =>
            {
                var vnHour = l.CreatedAt.AddHours(7).Hour;
                return vnHour >= 22 || vnHour < 5;
            }).ToList();

            var deleteOrSensitiveLogs = logs.Where(l =>
                l.Action.Contains("DELETE", StringComparison.OrdinalIgnoreCase) ||
                l.Action.Contains("ROLE", StringComparison.OrdinalIgnoreCase) ||
                l.Action.Contains("AI_CONFIG", StringComparison.OrdinalIgnoreCase) ||
                l.Action.Contains("CANCEL", StringComparison.OrdinalIgnoreCase)).ToList();

            var actorStats = logs.GroupBy(l => string.IsNullOrWhiteSpace(l.ActorEmail) ? "System" : l.ActorEmail)
                .Select(g => new
                {
                    Actor = g.Key,
                    Total = g.Count(),
                    Sensitive = g.Count(x => x.Action.Contains("DELETE", StringComparison.OrdinalIgnoreCase) || x.Action.Contains("CANCEL", StringComparison.OrdinalIgnoreCase))
                })
                .OrderByDescending(x => x.Total)
                .Take(6)
                .ToList();

            var summary = $"{users.Count} tài khoản ({adminCount} Admin) | {logs.Count} nhật ký | Nhạy cảm: {deleteOrSensitiveLogs.Count} | Giờ đêm (22h-05h): {nightLogs.Count} | Đơn hủy: {cancelledCount} | Điều chỉnh âm: {negAdjustCount}";
            var sb = new StringBuilder();
            var bullets = new List<string>
            {
                $"Tổng số tài khoản: {users.Count} (trong đó có {adminCount} tài khoản Admin).",
                $"Phát hiện {deleteOrSensitiveLogs.Count} thao tác nhạy cảm (xóa/đổi quyền/cấu hình AI/hủy đơn) và {nightLogs.Count} thao tác trong khung giờ 22:00-05:00.",
                $"Giao dịch rủi ro trong kỳ: {cancelledCount} đơn hủy, {negAdjustCount} lần điều chỉnh giảm tồn kho."
            };

            sb.AppendLine("Danh sách tài khoản hệ thống:");
            foreach (var u in users)
            {
                var emailDisp = anonymizePii ? PiiMasker.MaskEmail(u.Email) : u.Email;
                sb.AppendLine($"- [{u.Role}] {u.Name} ({emailDisp}) | Tạo ngày {u.CreatedAt.AddHours(7):dd/MM/yyyy}");
            }
            sb.AppendLine("Thống kê hoạt động theo nhân sự:");
            foreach (var a in actorStats)
            {
                var actorDisp = anonymizePii && a.Actor.Contains('@') ? PiiMasker.MaskEmail(a.Actor) : a.Actor;
                var line = $"{actorDisp}: {a.Total} thao tác (nhạy cảm: {a.Sensitive})";
                sb.AppendLine("- " + line);
                if (bullets.Count < 5) bullets.Add(line);
            }
            sb.AppendLine("Chi tiết nhật ký gần nhất:");
            foreach (var l in logs.Take(20))
            {
                var actorDisp = anonymizePii && l.ActorEmail.Contains('@') ? PiiMasker.MaskEmail(l.ActorEmail) : l.ActorEmail;
                sb.AppendLine($"- [{l.CreatedAt.AddHours(7):dd/MM HH:mm}] {actorDisp} -> {l.Action} ({l.EntityType}): {l.Details}");
            }
            return new CopilotContextResult(summary, sb.ToString(), bullets, new List<CopilotQuickActionDto>());
        }
    }
}
