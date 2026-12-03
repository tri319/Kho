namespace KhoBackend.Helpers
{
    public static class OrderStateMachine
    {
        public static readonly HashSet<string> ValidStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            "PENDING",
            "PROCESSING",
            "SHIPPED",
            "COMPLETED",
            "CANCELLED"
        };

        private static readonly Dictionary<string, HashSet<string>> AllowedTransitions = new(StringComparer.OrdinalIgnoreCase)
        {
            ["PENDING"] = new(StringComparer.OrdinalIgnoreCase) { "PROCESSING", "SHIPPED", "COMPLETED", "CANCELLED" },
            ["PROCESSING"] = new(StringComparer.OrdinalIgnoreCase) { "SHIPPED", "COMPLETED", "CANCELLED" },
            ["SHIPPED"] = new(StringComparer.OrdinalIgnoreCase) { "COMPLETED", "CANCELLED" },
            ["COMPLETED"] = new(StringComparer.OrdinalIgnoreCase),
            ["CANCELLED"] = new(StringComparer.OrdinalIgnoreCase)
        };

        public static string Normalize(string? status)
            => (status ?? string.Empty).Trim().ToUpperInvariant();

        public static bool IsTerminal(string? status)
        {
            var normalized = Normalize(status);
            return normalized == "COMPLETED" || normalized == "CANCELLED";
        }

        public static void ValidateTransition(string currentStatus, string targetStatus, string? actorRole)
        {
            var from = Normalize(currentStatus);
            var to = Normalize(targetStatus);

            if (!ValidStatuses.Contains(to))
            {
                throw new AppException(400, $"Trạng thái '{targetStatus}' không hợp lệ.");
            }

            if (from == "CANCELLED")
            {
                throw new AppException(400, "Đơn hàng đã hủy là trạng thái kết thúc, không thể chuyển đổi hoặc chỉnh sửa.");
            }

            if (from == to)
            {
                return;
            }

            if (from == "COMPLETED")
            {
                throw new AppException(400, $"Đơn hàng đã hoàn thành (COMPLETED) là trạng thái kết thúc, không thể chuyển sang '{to}'.");
            }

            if (!AllowedTransitions.TryGetValue(from, out var allowed) || !allowed.Contains(to))
            {
                throw new AppException(400, $"Không thể chuyển trạng thái đơn hàng từ '{from}' sang '{to}'.");
            }

            if (from == "SHIPPED" && to == "CANCELLED")
            {
                var isPrivileged = string.Equals(actorRole, "Admin", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(actorRole, "Manager", StringComparison.OrdinalIgnoreCase);
                if (!isPrivileged)
                {
                    throw new AppException(403, "Chỉ Quản trị viên (Admin) hoặc Quản lý (Manager) mới được phép hủy đơn hàng đã xuất giao (SHIPPED).");
                }
            }
        }
    }
}
