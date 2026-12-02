using System.Globalization;
using System.Text;
using KhoBackend.DTOs.Chat;

namespace KhoBackend.Services.Implementations.Copilot
{
    internal static class CopilotFallbackAnalyzer
    {
        public static string BuildFallbackMarkdown(
            string module,
            string taskType,
            string metricsSummary,
            IReadOnlyList<string> detailBullets,
            string? customPrompt)
        {
            var sb = new StringBuilder();
            var moduleTitle = module switch
            {
                "dashboard" => "Tổng quan Điều hành KhoXR",
                "products" => "Chiến lược Sản phẩm & Tồn kho",
                "categories" => "Cơ cấu Danh mục Hàng hóa",
                "inventory" => "Vận hành Xuất - Nhập - Tồn",
                "orders" => "Đơn hàng, Công nợ & Giao vận",
                "customers" => "Chăm sóc Khách hàng & Thu hồi Công nợ",
                "suppliers" => "Đánh giá Nhà cung cấp & Nhập hàng",
                "reports" => "Phân tích Doanh thu & Biên lợi nhuận",
                "security_audit" => "Kiểm toán Bảo mật & Nhật ký Hệ thống",
                _ => "Phân tích Dữ liệu KhoXR"
            };

            sb.AppendLine($"### 📊 {moduleTitle} (Phân tích Định lượng SQL Server)");
            sb.AppendLine($"- **Chế độ tác vụ:** `{taskType}`");
            sb.AppendLine($"- **Số liệu thực tế:** {metricsSummary}");
            if (!string.IsNullOrWhiteSpace(customPrompt))
            {
                sb.AppendLine($"- **Yêu cầu bổ sung:** {customPrompt.Trim()}");
            }
            sb.AppendLine();

            if (detailBullets.Count > 0)
            {
                sb.AppendLine("### 🎯 Điểm trọng tâm cần lưu ý");
                foreach (var b in detailBullets)
                {
                    sb.AppendLine($"- {b}");
                }
                sb.AppendLine();
            }

            sb.AppendLine("### ✅ Hành động khuyến nghị tiếp theo");
            sb.AppendLine(GetNextActionsByModule(module));
            return sb.ToString();
        }

        private static string GetNextActionsByModule(string module) => module switch
        {
            "products" =>
                "- Ưu tiên xuất trước (FEFO) các mã cận hạn sử dụng và áp dụng giảm giá bậc thang 15%-40% cho nhóm lưu kho lâu.\n" +
                "- Tạm ngưng nhập mới các mã có tồn kho vượt gấp 2 lần định mức tối thiểu.",
            "orders" =>
                "- Rà soát các đơn đang ở trạng thái `PENDING` / `CONFIRMED` để đẩy nhanh xử lý xuất kho.\n" +
                "- Nhắc thanh toán các đơn còn dư nợ cao trước khi xuất thêm đơn mới.",
            "inventory" =>
                "- Đối chiếu chứng từ các phiếu nhập/xuất giá trị lớn gần nhất với tồn kho thực tế trên kệ.\n" +
                "- Kiểm tra định kỳ các phiếu điều chỉnh (`ADJUST`) để đảm bảo không thất thoát.",
            "customers" =>
                "- Nhóm khách hàng có dư nợ cao cần gửi lịch đối chiếu công nợ định kỳ.\n" +
                "- Nhóm khách hàng mua nhiều nên áp dụng ưu đãi giữ chân hoặc combo định kỳ.",
            "suppliers" =>
                "- Tập trung đàm phán chiết khấu với top nhà cung cấp có giá trị nhập lớn nhất.\n" +
                "- Đa dạng hóa nguồn hàng cho các danh mục phụ thuộc 1 nhà cung cấp.",
            "categories" =>
                "- Cơ cấu lại vốn cho danh mục có tỷ trọng vốn đọng cao nhưng tốc độ ra hàng chậm.\n" +
                "- Mở rộng SKU ở các danh mục có biên lợi nhuận tốt.",
            "reports" =>
                "- Theo dõi sát chênh lệch giữa doanh thu ghi nhận và thực thu để kiểm soát dòng tiền.\n" +
                "- Đẩy mạnh nhóm hàng có biên lợi nhuận cao trong kỳ tới.",
            "security_audit" =>
                "- Kiểm tra các thao tác xóa/sửa cấu hình, thay đổi phân quyền và đăng nhập bất thường trong `AuditLogs`.\n" +
                "- Đảm bảo nguyên tắc phân quyền tối thiểu giữa `Admin` và `Employee`.",
            _ =>
                "- Ưu tiên xử lý cảnh báo tồn thấp, đơn hàng chờ duyệt và công nợ quá hạn trong ngày hôm nay."
        };

        public static string FormatVnd(decimal amount, CultureInfo vi)
            => $"{amount.ToString("N0", vi)} ₫";
    }
}
