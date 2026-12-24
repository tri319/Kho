using System.Globalization;
using System.Text;
using KhoBackend.DTOs.Chat;

namespace KhoBackend.Services.Implementations.Chat
{
    internal static class ProductAiAdvisorHelper
    {
        public static string NormalizeTaskType(string? taskType)
        {
            var t = (taskType ?? string.Empty).Trim().ToLowerInvariant();
            return t switch
            {
                "business_clearance" or "combo_bundling" or "marketing_campaign"
                    or "inventory_capital" or "warehouse_tasks" or "custom_task" => t,
                _ => "business_clearance"
            };
        }

        public static string BuildAdvisorTaskInstruction(string taskType, string? customPrompt)
        {
            var note = string.IsNullOrWhiteSpace(customPrompt) ? string.Empty : $"\nYêu cầu bổ sung của quản lý: {customPrompt.Trim()}";
            return taskType switch
            {
                "business_clearance" =>
                    "NHIỆM VỤ: Đề xuất Chiến lược Kinh doanh & Xả hàng Bậc thang.\n" +
                    "Hãy phân nhóm sản phẩm theo mức độ khẩn cấp (hết hạn / cận date theo số ngày còn lại hoặc số ngày tồn đọng), đề xuất % giảm giá bậc thang cụ thể (ví dụ 10%, 20%, 35%, 50%), ước tính dòng tiền thu hồi dự kiến so với rủi ro phải hủy bỏ mất 100% vốn." + note,
                "combo_bundling" =>
                    "NHIỆM VỤ: Đề xuất Chiến lược Ghép Combo & Bán chéo.\n" +
                    "Dựa trên danh sách Top sản phẩm bán chạy 60 ngày qua và nhóm hàng đang lọc, hãy thiết kế 3-5 gói Combo cụ thể (tên Combo, thành phần SKU bán chạy + SKU cần đẩy, giá bán đề xuất, mức tiết kiệm cho khách) để tối ưu tốc độ ra hàng." + note,
                "marketing_campaign" =>
                    "NHIỆM VỤ: Soạn Nội dung Marketing & Khuyến mãi Thực chiến.\n" +
                    "Hãy viết: (1) 1 bài đăng Facebook Fanpage thu hút, (2) 1 mẫu tin nhắn Zalo/SMS gửi khách quen, (3) 3 khẩu hiệu Flash Sale đặt tại quầy/standee. Phải nêu đúng tên sản phẩm, giá bán gốc và mức ưu đãi cụ thể." + note,
                "inventory_capital" =>
                    "NHIỆM VỤ: Tối ưu Kế hoạch Nhập hàng & Vốn Lưu động.\n" +
                    "Phân tích lượng vốn đang bị chôn theo từng nhóm hàng, chỉ rõ những mã cần TẠM NGƯNG nhập mới, mã cần giảm định mức tồn kho tối thiểu và phương án xoay vòng vốn nhanh nhất." + note,
                "warehouse_tasks" =>
                    "NHIỆM VỤ: Lập Checklist Công việc Vận hành Kho Ngay Hôm Nay.\n" +
                    "Tạo danh sách việc cần làm theo thứ tự ưu tiên cho thủ kho & nhân viên: đảo kệ theo nguyên tắc FEFO đưa hàng cận date ra trước, kiểm tra cảm quan/bao bì, tách riêng lô hết hạn (<=0 ngày) để lập phiếu xuất hủy/trả NCC." + note,
                _ =>
                    "NHIỆM VỤ: Phân tích & Tư vấn Theo Yêu Cầu Riêng.\n" +
                    "Hãy trả lời trực tiếp, sâu sắc và bám sát dữ liệu thực tế của tập sản phẩm đang lọc." + note
            };
        }

        public static string BuildQuantitativeFallbackAdvice(
            string taskType,
            string? filterSummary,
            string? customPrompt,
            ProductAiAdvisorSummaryDto summary,
            List<(string Sku, string Name, decimal Price, decimal CostPrice, int StockQuantity, int MinStockLevel, DateTime? ExpiryDate, DateTime CreatedAt)> items,
            List<(string Sku, string Name, decimal Price, int SoldQty)> topSellers,
            DateTime todayUtc,
            DateTime nowUtc,
            CultureInfo vi,
            bool includeFinancialSensitive = true)
        {
            var sb = new StringBuilder();
            var filterLabel = string.IsNullOrWhiteSpace(filterSummary) ? "Tập sản phẩm đang lọc" : filterSummary.Trim();

            sb.AppendLine($"### 📊 Phân tích Định lượng KhoXR ({filterLabel})");
            sb.AppendLine($"- **Tổng quy mô:** {summary.TotalMatchedProducts} mặt hàng | **{summary.TotalStockUnits:N0}** đơn vị tồn kho.");
            sb.AppendLine(includeFinancialSensitive
                ? $"- **Tổng vốn tồn (Giá vốn):** {summary.TotalCostValue.ToString("N0", vi)} đ | **Giá trị bán lẻ niêm yết:** {summary.TotalRetailValue.ToString("N0", vi)} đ."
                : $"- **Giá trị bán lẻ niêm yết:** {summary.TotalRetailValue.ToString("N0", vi)} đ.");
            sb.AppendLine($"- **Cảnh báo:** {summary.ExpiredCount} mã đã hết hạn | {summary.ExpiringSoonCount} mã cận date (≤30 ngày) | {summary.LowStockCount} mã tồn thấp.");
            if (!string.IsNullOrWhiteSpace(customPrompt))
            {
                sb.AppendLine($"- **Ghi chú quản lý:** {customPrompt.Trim()}");
            }
            sb.AppendLine();

            if (taskType == "business_clearance")
            {
                AppendClearanceSection(sb, items, todayUtc, nowUtc, vi);
            }
            else if (taskType == "combo_bundling")
            {
                AppendComboSection(sb, items, topSellers, vi);
            }
            else if (taskType == "marketing_campaign")
            {
                var lead = items.First();
                var promoPrice = Math.Round(lead.Price * 0.80m, 0);
                sb.AppendLine("### 📣 Mẫu Nội dung Marketing & Flash Sale");
                sb.AppendLine($"- **Bài đăng Facebook:** \"🔥 FLASH SALE KHOXR CUỐI TUẦN! Săn ngay **{lead.Name}** giảm sốc chỉ còn **{promoPrice.ToString("N0", vi)} đ** (giá gốc {lead.Price.ToString("N0", vi)} đ). Số lượng kho chỉ còn {lead.StockQuantity} sản phẩm — chốt đơn ngay!\"");
                sb.AppendLine($"- **Tin nhắn Zalo/SMS:** \"KhoXR tri ân khách hàng: Ưu đãi riêng {summary.TotalMatchedProducts} mặt hàng thiết yếu (nổi bật {lead.Name} chỉ {promoPrice.ToString("N0", vi)} đ). Áp dụng hết tuần này!\"");
                sb.AppendLine($"- **Khẩu hiệu tại quầy:** \"Giá Sốc Tại Kho — Tiết Kiệm Đến 20-30% Hôm Nay!\"");
            }
            else if (taskType == "inventory_capital")
            {
                sb.AppendLine("### 💰 Kế hoạch Tối ưu Vốn Lưu động & Nhập hàng");
                var orderedForCap = includeFinancialSensitive
                    ? items.OrderByDescending(x => x.CostPrice * x.StockQuantity)
                    : items.OrderByDescending(x => x.Price * x.StockQuantity);
                foreach (var it in orderedForCap.Take(6))
                {
                    var locked = it.CostPrice * it.StockQuantity;
                    var action = it.StockQuantity > it.MinStockLevel * 2
                        ? "TẠM NGƯNG nhập thêm, ưu tiên đẩy tồn"
                        : "Giữ định mức tối thiểu, chỉ nhập bổ sung khi dưới ngưỡng";
                    var capitalInfo = includeFinancialSensitive ? $"Vốn chôn **{locked.ToString("N0", vi)} đ** (" : "(";
                    sb.AppendLine($"- **[{it.Sku}] {it.Name}:** {capitalInfo}Tồn {it.StockQuantity} / Min {it.MinStockLevel}) → {action}.");
                }
            }
            else if (taskType == "warehouse_tasks")
            {
                sb.AppendLine("### ✅ Checklist Công việc Kho Hôm Nay (FEFO)");
                sb.AppendLine($"1. **Tách lô quá hạn ({summary.ExpiredCount} mã):** Kiểm tra, dán nhãn 'HÀNG CHỜ XỬ LÝ' và lập phiếu xuất hủy/trả NCC.");
                sb.AppendLine($"2. **Đảo kệ FEFO ({summary.ExpiringSoonCount} mã cận date):** Đưa toàn bộ hàng hạn gần nhất ra mặt trước kệ xuất.");
                sb.AppendLine("3. **Kiểm tra cảm quan & bao bì:** Rà soát 5 mã tồn vốn cao nhất để đảm bảo không ẩm mốc/móp méo.");
                foreach (var it in items.Take(4))
                {
                    sb.AppendLine($"   - Kiểm đếm thực tế [{it.Sku}] {it.Name} (Hệ thống đang ghi: {it.StockQuantity}).");
                }
            }
            else
            {
                sb.AppendLine("### ✍️ Tổng hợp theo Tập Sản phẩm Đang lọc");
                foreach (var it in items.Take(6))
                {
                    var costInfo = includeFinancialSensitive ? $" | Giá vốn {it.CostPrice.ToString("N0", vi)} đ" : string.Empty;
                    sb.AppendLine($"- **[{it.Sku}] {it.Name}**: Tồn {it.StockQuantity}{costInfo} | Giá bán {it.Price.ToString("N0", vi)} đ.");
                }
            }

            return sb.ToString();
        }

        private static void AppendClearanceSection(
            StringBuilder sb,
            List<(string Sku, string Name, decimal Price, decimal CostPrice, int StockQuantity, int MinStockLevel, DateTime? ExpiryDate, DateTime CreatedAt)> items,
            DateTime todayUtc,
            DateTime nowUtc,
            CultureInfo vi)
        {
            sb.AppendLine("### 📈 Đề xuất Xả hàng Bậc thang (Theo dữ liệu thực tế)");
            foreach (var it in items.Take(8))
            {
                decimal discountPct = 0.15m;
                string reason = $"Lưu kho {(int)Math.Max(0, (nowUtc - it.CreatedAt).TotalDays)} ngày";
                if (it.ExpiryDate.HasValue)
                {
                    var days = (int)(it.ExpiryDate.Value.Date - todayUtc).TotalDays;
                    if (days < 0)
                    {
                        discountPct = 0m;
                        reason = $"Đã quá hạn {-days} ngày — KHÔNG BÁN, cần tách lô hủy/trả NCC";
                    }
                    else if (days <= 7) { discountPct = 0.45m; reason = $"Còn {days} ngày hết hạn — xả gấp -45%"; }
                    else if (days <= 15) { discountPct = 0.30m; reason = $"Còn {days} ngày hết hạn — giảm sâu -30%"; }
                    else if (days <= 30) { discountPct = 0.18m; reason = $"Còn {days} ngày hết hạn — ưu đãi -18%"; }
                    else { discountPct = 0.10m; reason = $"Còn {days} ngày — kích cầu nhẹ -10%"; }
                }
                else
                {
                    var age = (int)Math.Max(0, (nowUtc - it.CreatedAt).TotalDays);
                    if (age > 180) discountPct = 0.30m;
                    else if (age > 90) discountPct = 0.20m;
                }

                var targetPrice = Math.Round(it.Price * (1 - discountPct), 0);
                var expectedCash = targetPrice * it.StockQuantity;
                sb.AppendLine($"- **[{it.Sku}] {it.Name}** (Tồn {it.StockQuantity}): {reason}. Giá xả đề xuất: **{targetPrice.ToString("N0", vi)} đ** (thu hồi tối đa ~{expectedCash.ToString("N0", vi)} đ).");
            }
        }

        private static void AppendComboSection(
            StringBuilder sb,
            List<(string Sku, string Name, decimal Price, decimal CostPrice, int StockQuantity, int MinStockLevel, DateTime? ExpiryDate, DateTime CreatedAt)> items,
            List<(string Sku, string Name, decimal Price, int SoldQty)> topSellers,
            CultureInfo vi)
        {
            sb.AppendLine("### 🎁 Gợi ý Ghép Combo & Bán chéo");
            if (topSellers.Count > 0)
            {
                sb.AppendLine("**Nhóm hàng chủ lực bán chạy 60 ngày qua để kéo đơn:**");
                foreach (var ts in topSellers.Take(5))
                {
                    sb.AppendLine($"- [{ts.Sku}] {ts.Name} (Đã bán {ts.SoldQty} | Giá {ts.Price.ToString("N0", vi)} đ)");
                }
                sb.AppendLine();
                sb.AppendLine("**Đề xuất cặp Combo nhanh:**");
                int pairCount = Math.Min(4, Math.Min(items.Count, topSellers.Count));
                for (int i = 0; i < pairCount; i++)
                {
                    var slow = items[i];
                    var fast = topSellers[i];
                    var comboSum = fast.Price + slow.Price;
                    var comboPrice = Math.Round(comboSum * 0.85m, 0);
                    sb.AppendLine($"- **Combo #{i + 1}:** Mua [{fast.Sku}] {fast.Name} + [{slow.Sku}] {slow.Name} → Giá Combo **{comboPrice.ToString("N0", vi)} đ** (giảm 15% so với lẻ {comboSum.ToString("N0", vi)} đ).");
                }
            }
            else
            {
                sb.AppendLine("- Chưa có đủ dữ liệu đơn hàng 60 ngày gần đây; đề xuất ghép 2 mã tồn cao nhất thành gói mua 1 tặng 1 hoặc giảm 15% khi mua kèm.");
            }
        }
    }
}
