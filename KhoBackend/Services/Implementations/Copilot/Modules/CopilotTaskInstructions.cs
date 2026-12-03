namespace KhoBackend.Services.Implementations.Copilot.Modules
{
    internal static class CopilotTaskInstructions
    {
        public static string GetTaskInstruction(string module, string taskType) => module switch
        {
            "dashboard" => taskType switch
            {
                "daily_briefing" => "TÁC VỤ: Bản tin điều hành đầu ngày — chỉ đích danh 3 việc khẩn cấp nhất chủ kho cần làm ngay hôm nay kèm con số cụ thể từ SQL Server.",
                "anomaly_alert" => "TÁC VỤ: Phát hiện điểm nghẽn & rủi ro — chỉ ra sụt giảm doanh thu (nếu có), đơn treo PENDING, nguy cơ đứt hàng chủ lực hoặc hủy hàng cận hạn.",
                "growth_strategy" => "TÁC VỤ: Đề xuất chiến lược đẩy doanh số trong tuần dựa trên cơ cấu tồn kho và công nợ hiện tại.",
                _ => "TÁC VỤ: Trả lời câu hỏi điều hành tự chọn dựa trên số liệu thực tế."
            },
            "categories" => taskType switch
            {
                "portfolio_balance" => "TÁC VỤ: Tối ưu cơ cấu vốn theo ngành hàng — chỉ rõ danh mục nào chôn vốn lớn nhưng doanh thu 60 ngày thấp cần thu hẹp, và danh mục quay vòng nhanh cần mở rộng.",
                "misplaced_audit" => "TÁC VỤ: Rà soát danh mục rỗng, trùng lặp hoặc sản phẩm có dấu hiệu gắn nhầm nhóm hàng.",
                "pricing_tier" => "TÁC VỤ: Đề xuất chiến lược định giá và biên lợi nhuận mục tiêu cho từng ngành hàng.",
                _ => "TÁC VỤ: Phân tích tổng hợp hiệu quả danh mục."
            },
            "inventory" => taskType switch
            {
                "restock_forecast" => "TÁC VỤ: Dự báo đứt hàng & Đề xuất số lượng cần nhập cho 14-30 ngày tới dựa trên tốc độ bán/ngày và Days of Supply.",
                "cycle_count_plan" => "TÁC VỤ: Gợi ý danh sách ưu tiên kiểm kê kho hôm nay (các mã biến động mạnh, giá trị cao hoặc từng điều chỉnh lệch tồn).",
                "fefo_dispatch_check" => "TÁC VỤ: Cảnh báo thứ tự xuất kho FEFO & hàng cận hạn cần đẩy gấp.",
                "voucher_anomaly" => "TÁC VỤ: Rà soát lịch sử phiếu nhập/xuất bất thường trong kỳ chọn lọc.",
                _ => "TÁC VỤ: Phân tích vận hành Xuất - Nhập - Tồn."
            },
            "orders" => taskType switch
            {
                "fulfillment_priority" => "TÁC VỤ: Xếp thứ tự ưu tiên đóng gói & giao hàng (ưu tiên đơn giá trị lớn, đơn chờ lâu hoặc đơn chứa hàng thực phẩm cần giao sớm).",
                "cancellation_insight" => "TÁC VỤ: Phân tích nguyên nhân đơn hủy / đơn treo và đề xuất cách khắc phục.",
                "customer_message" => "TÁC VỤ: Soạn mẫu tin nhắn CSKH chuẩn lịch sự (xác nhận đơn, thông báo đang giao, xin lỗi trễ hoặc nhắc thanh toán khéo léo) gắn đúng mã đơn và tên khách.",
                "promotion_bundle" => "TÁC VỤ: Đề xuất chương trình mua kèm tăng giá trị trung bình đơn (AOV).",
                _ => "TÁC VỤ: Phân tích quản trị đơn hàng."
            },
            "customers" => taskType switch
            {
                "rfm_segmentation" => "TÁC VỤ: Phân nhóm Khách hàng theo RFM (Khách VIP chủ lực, Khách mua đều, Khách ngủ đông >30 ngày, Khách mới 1 đơn) kèm đề xuất hành động từng nhóm.",
                "winback_campaign" => "TÁC VỤ: Xây dựng chiến dịch kéo khách ngủ đông quay lại (kèm mẫu tin nhắn Zalo/SMS cá nhân hóa dựa trên món khách từng hay mua).",
                "vip_care" => "TÁC VỤ: Đề xuất chính sách chăm sóc, tích điểm & chiết khấu giữ chân Top khách VIP.",
                "single_customer_pitch" => "TÁC VỤ: Phân tích sâu lịch sử mua hàng riêng của vị khách được chọn và soạn tin nhắn gợi ý đúng mặt hàng sẵn kho nên chào bán hôm nay.",
                _ => "TÁC VỤ: Phân tích chăm sóc khách hàng CRM."
            },
            "suppliers" => taskType switch
            {
                "supplier_scorecard" => "TÁC VỤ: Chấm điểm hiệu quả & rủi ro từng Nhà cung cấp (tỷ trọng bán chạy vs tồn đọng, biến động đơn giá nhập).",
                "price_negotiation" => "TÁC VỤ: Đưa ra luận điểm đàm phán chiết khấu / giãn công nợ dựa trên sản lượng đã nhập thực tế.",
                "draft_purchase_order" => "TÁC VỤ: Tự động soạn Thư / Tin nhắn Đặt hàng (Purchase Order) chuyên nghiệp gửi Nhà cung cấp cho các mặt hàng đang thiếu tồn kho, có bảng Tên hàng | ĐVT | Số lượng dự kiến để copy gửi Zalo/Email ngay.",
                "diversify_risk" => "TÁC VỤ: Cảnh báo rủi ro phụ thuộc nguồn cung (>50% giá trị nhập từ 1 NCC) & gợi ý phân bổ đơn nhập.",
                _ => "TÁC VỤ: Đánh giá và tối ưu thu mua Nhà cung cấp."
            },
            "reports" => taskType switch
            {
                "chart_narrative" => "TÁC VỤ: Đọc hiểu biểu đồ & Giải thích biến động doanh thu — chỉ rõ vì sao kỳ này tăng/giảm so với kỳ liền trước, mặt hàng nào kéo doanh thu lên hoặc xuống.",
                "revenue_forecast" => "TÁC VỤ: Dự báo doanh thu & dòng tiền 7-30 ngày tới dựa trên xu hướng thực tế và tốc độ bán.",
                "profit_optimization" => "TÁC VỤ: Đề xuất cắt giảm chi phí chôn vốn (hàng ế không bán được trong kỳ) & tối ưu biên lợi nhuận.",
                "executive_report" => "TÁC VỤ: Soạn Báo cáo Quản trị Tổng hợp chuẩn văn phong điều hành dành cho Giám đốc (Tình hình kinh doanh, Tài chính công nợ, Rủi ro tồn kho, Kế hoạch kỳ tới).",
                _ => "TÁC VỤ: Phân tích báo cáo tài chính kho."
            },
            "security_audit" => taskType switch
            {
                "anomaly_scan" => "TÁC VỤ: Quét hành vi bất thường & Chống thất thoát nội bộ (xóa/sửa liên tục, hủy đơn bất thường, điều chỉnh âm tồn kho, thao tác trong khung giờ 22:00-05:00).",
                "rbac_review" => "TÁC VỤ: Rà soát phân quyền tài khoản Users (cảnh báo số lượng Admin, nguyên tắc tối thiểu quyền).",
                "audit_summary" => "TÁC VỤ: Tóm tắt nhật ký hoạt động hệ thống theo từng nhân sự trong kỳ.",
                _ => "TÁC VỤ: Giám sát an ninh hệ thống KhoXR."
            },
            _ => string.Empty
        };
    }
}
