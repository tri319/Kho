using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace KhoBackend.Services.Implementations.Email
{
    internal sealed class EmailReportTopProductItem
    {
        public string Sku { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public int TotalSold { get; init; }
        public decimal TotalRevenue { get; init; }
    }

    internal sealed class EmailReportLowStockItem
    {
        public string Sku { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public int StockQuantity { get; init; }
        public int MinStockLevel { get; init; }
    }

    internal sealed class EmailReportExpiringBatchItem
    {
        public int ProductId { get; init; }
        public string Sku { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string BatchNumber { get; init; } = string.Empty;
        public int Quantity { get; init; }
        public DateTime ExpiryDate { get; init; }
        public int DaysRemaining { get; init; }
    }

    internal sealed class EmailReportSnapshot
    {
        public string FrequencyLabel { get; init; } = "Báo cáo Ngày";
        public string PeriodLabel { get; init; } = string.Empty;
        public string GeneratedLocalTimeText { get; init; } = string.Empty;
        public int TotalOrders { get; init; }
        public int CompletedOrders { get; init; }
        public int PendingOrders { get; init; }
        public int CancelledOrders { get; init; }
        public decimal OrderRevenue { get; init; }
        public decimal CollectedRevenue { get; init; }
        public decimal TotalCustomerDebt { get; init; }
        public int DebtOrdersCount { get; init; }
        public int TotalProducts { get; init; }
        public int TotalStockQuantity { get; init; }
        public decimal TotalInventoryCostValue { get; init; }
        public decimal TotalInventoryRetailValue { get; init; }
        public int LowStockTotalCount { get; init; }
        public List<EmailReportTopProductItem> TopSellingProducts { get; init; } = new();
        public List<EmailReportLowStockItem> LowStockProducts { get; init; } = new();
        public List<EmailReportExpiringBatchItem> ExpiringBatches { get; init; } = new();
    }

    internal static partial class EmailReportHtmlBuilder
    {
        private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

        [GeneratedRegex(@"\*\*(.+?)\*\*")]
        private static partial Regex BoldMarkdownRegex();

        public static string FormatVnd(decimal amount)
            => $"{amount.ToString("N0", ViCulture)} ₫";

        private static string Enc(string? s) => WebUtility.HtmlEncode(s) ?? string.Empty;

        public static string BuildHtml(
            EmailReportSnapshot snapshot,
            string senderName,
            string executiveSummaryText,
            bool includeAiSection,
            bool usedLiveAi,
            string modelUsed)
        {
            Func<string?, string> enc = Enc;
            var sb = new StringBuilder(8192);

            sb.Append("""
<!DOCTYPE html>
<html lang="vi">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>Báo Cáo Kinh Doanh KhoXR</title>
</head>
<body style="margin:0;padding:0;background-color:#F5F2EB;font-family:'Segoe UI',Roboto,Helvetica,Arial,sans-serif;color:#141413;-webkit-font-smoothing:antialiased;">
  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background-color:#F5F2EB;padding:24px 12px;">
    <tr>
      <td align="center">
        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="max-width:640px;background-color:#FFFFFF;border-radius:18px;border:1px solid #E7E0D3;overflow:hidden;box-shadow:0 8px 28px rgba(20,20,19,0.08);">
          <!-- HEADER BANNER -->
          <tr>
            <td style="background-color:#141413;padding:24px 26px;border-bottom:3px solid #F59E0B;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                <tr>
                  <td style="vertical-align:middle;">
                    <span style="display:inline-block;background-color:#F59E0B;color:#141413;font-size:11px;font-weight:800;letter-spacing:0.6px;text-transform:uppercase;padding:4px 10px;border-radius:999px;">
""");
            sb.Append(enc(snapshot.FrequencyLabel));
            sb.Append("""
                    </span>
                    <h1 style="margin:10px 0 4px 0;font-size:21px;line-height:1.3;font-weight:800;color:#FFFFFF;">
                      Tổng Hợp Vận Hành &amp; Kinh Doanh KhoXR
                    </h1>
                    <p style="margin:0;font-size:13px;color:#D6D3CD;">
                      Kỳ báo cáo: <strong style="color:#FDE68A;">
""");
            sb.Append(enc(snapshot.PeriodLabel));
            sb.Append("""
</strong> &bull; Xuất lúc 
""");
            sb.Append(enc(snapshot.GeneratedLocalTimeText));
            sb.Append("""
                    </p>
                  </td>
                </tr>
              </table>
            </td>
          </tr>

          <!-- KPI CARDS GRID (2x2 Table for Gmail Compatibility) -->
          <tr>
            <td style="padding:22px 24px 10px 24px;background-color:#FFFDF9;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                <tr>
                  <td width="50%" style="padding:0 6px 12px 0;vertical-align:top;">
                    <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background-color:#FAF7F2;border:1px solid #E7E0D3;border-radius:12px;">
                      <tr>
                        <td style="padding:14px 16px;">
                          <div style="font-size:11px;font-weight:700;color:#78716C;text-transform:uppercase;letter-spacing:0.4px;">Doanh Thu Thực Thu</div>
                          <div style="font-size:20px;font-weight:800;color:#047857;margin-top:6px;">
""");
            sb.Append(enc(FormatVnd(snapshot.CollectedRevenue)));
            sb.Append("""
</div>
                          <div style="font-size:12px;color:#57534E;margin-top:4px;">Tổng đơn trong kỳ: <strong>
""");
            sb.Append(enc(FormatVnd(snapshot.OrderRevenue)));
            sb.Append("""
</strong></div>
                        </td>
                      </tr>
                    </table>
                  </td>
                  <td width="50%" style="padding:0 0 12px 6px;vertical-align:top;">
                    <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background-color:#FAF7F2;border:1px solid #E7E0D3;border-radius:12px;">
                      <tr>
                        <td style="padding:14px 16px;">
                          <div style="font-size:11px;font-weight:700;color:#78716C;text-transform:uppercase;letter-spacing:0.4px;">Đơn Hàng Trong Kỳ</div>
                          <div style="font-size:20px;font-weight:800;color:#141413;margin-top:6px;">
""");
            sb.Append(snapshot.TotalOrders.ToString(ViCulture));
            sb.Append("""
 đơn</div>
                          <div style="font-size:12px;color:#57534E;margin-top:4px;">
                            <span style="color:#047857;font-weight:700;">Hoàn thành: 
""");
            sb.Append(snapshot.CompletedOrders.ToString(ViCulture));
            sb.Append("""
</span> &bull;
                            <span style="color:#B45309;font-weight:700;">Chờ: 
""");
            sb.Append(snapshot.PendingOrders.ToString(ViCulture));
            sb.Append("""
</span> &bull;
                            <span style="color:#B91C1C;font-weight:700;">Hủy: 
""");
            sb.Append(snapshot.CancelledOrders.ToString(ViCulture));
            sb.Append("""
</span>
                          </div>
                        </td>
                      </tr>
                    </table>
                  </td>
                </tr>
                <tr>
                  <td width="50%" style="padding:0 6px 12px 0;vertical-align:top;">
                    <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background-color:#FAF7F2;border:1px solid #E7E0D3;border-radius:12px;">
                      <tr>
                        <td style="padding:14px 16px;">
                          <div style="font-size:11px;font-weight:700;color:#78716C;text-transform:uppercase;letter-spacing:0.4px;">Tổng Giá Trị Tồn Kho</div>
                          <div style="font-size:20px;font-weight:800;color:#141413;margin-top:6px;">
""");
            sb.Append(enc(FormatVnd(snapshot.TotalInventoryCostValue)));
            sb.Append("""
</div>
                          <div style="font-size:12px;color:#57534E;margin-top:4px;">
                            Niêm yết: <strong>
""");
            sb.Append(enc(FormatVnd(snapshot.TotalInventoryRetailValue)));
            sb.Append("""
</strong> (
""");
            sb.Append(snapshot.TotalStockQuantity.ToString("N0", ViCulture));
            sb.Append("""
 sp)
                          </div>
                        </td>
                      </tr>
                    </table>
                  </td>
                  <td width="50%" style="padding:0 0 12px 6px;vertical-align:top;">
                    <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background-color:#FAF7F2;border:1px solid #E7E0D3;border-radius:12px;">
                      <tr>
                        <td style="padding:14px 16px;">
                          <div style="font-size:11px;font-weight:700;color:#78716C;text-transform:uppercase;letter-spacing:0.4px;">Công Nợ Phải Thu &amp; Cảnh Báo</div>
                          <div style="font-size:20px;font-weight:800;color:#B45309;margin-top:6px;">
""");
            sb.Append(enc(FormatVnd(snapshot.TotalCustomerDebt)));
            sb.Append("""
</div>
                          <div style="font-size:12px;color:#57534E;margin-top:4px;">
                            <strong>
""");
            sb.Append(snapshot.DebtOrdersCount.ToString(ViCulture));
            sb.Append("""
</strong> đơn còn nợ &bull; <strong>
""");
            sb.Append(snapshot.LowStockTotalCount.ToString(ViCulture));
            sb.Append("""
</strong> SP chạm mức tồn tối thiểu
                          </div>
                        </td>
                      </tr>
                    </table>
                  </td>
                </tr>
              </table>
            </td>
          </tr>
""");

            if (includeAiSection && !string.IsNullOrWhiteSpace(executiveSummaryText))
            {
                var badgeLabel = usedLiveAi
                    ? $"AI Giám Đốc Vận Hành • {modelUsed}"
                    : "Nhận Định Định Lượng Dự Phòng • SQL Analytics";
                var formattedBody = FormatEncodedSummaryToSafeHtml(executiveSummaryText);

                sb.Append("""
          <!-- AI EXECUTIVE SUMMARY -->
          <tr>
            <td style="padding:6px 24px 18px 24px;background-color:#FFFDF9;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background-color:#FFFBEB;border:1px solid #FDE68A;border-left:4px solid #F59E0B;border-radius:12px;">
                <tr>
                  <td style="padding:16px 18px;">
                    <div style="margin-bottom:8px;">
                      <span style="display:inline-block;background-color:#141413;color:#FDE68A;font-size:11px;font-weight:700;padding:3px 10px;border-radius:999px;">
""");
                sb.Append(enc(badgeLabel));
                sb.Append("""
                      </span>
                    </div>
                    <div style="font-size:13.5px;line-height:1.62;color:#292524;">
""");
                sb.Append(formattedBody);
                sb.Append("""
                    </div>
                  </td>
                </tr>
              </table>
            </td>
          </tr>
""");
            }

            // TOP SELLING PRODUCTS TABLE
            sb.Append("""
          <!-- TOP SELLING PRODUCTS -->
          <tr>
            <td style="padding:6px 24px 18px 24px;">
              <h2 style="margin:0 0 10px 0;font-size:15px;font-weight:800;color:#141413;border-bottom:1px solid #E7E0D3;padding-bottom:6px;">
                Top Sản Phẩm Bán Chạy Trong Kỳ
              </h2>
""");
            if (snapshot.TopSellingProducts.Count == 0)
            {
                sb.Append("""
              <p style="margin:0;font-size:13px;color:#78716C;font-style:italic;">Chưa ghi nhận sản phẩm phát sinh đơn hàng trong kỳ báo cáo.</p>
""");
            }
            else
            {
                sb.Append("""
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="border-collapse:collapse;border:1px solid #E7E0D3;border-radius:10px;overflow:hidden;font-size:13px;">
                <thead>
                  <tr style="background-color:#1C1917;color:#FFFFFF;">
                    <th align="left" style="padding:9px 10px;font-size:11.5px;text-transform:uppercase;">SKU</th>
                    <th align="left" style="padding:9px 10px;font-size:11.5px;text-transform:uppercase;">Sản Phẩm</th>
                    <th align="right" style="padding:9px 10px;font-size:11.5px;text-transform:uppercase;">SL Bán</th>
                    <th align="right" style="padding:9px 10px;font-size:11.5px;text-transform:uppercase;">Doanh Số</th>
                  </tr>
                </thead>
                <tbody>
""");
                for (int i = 0; i < snapshot.TopSellingProducts.Count; i++)
                {
                    var item = snapshot.TopSellingProducts[i];
                    var rowBg = i % 2 == 0 ? "#FFFFFF" : "#FAF7F2";
                    sb.Append($"""
                  <tr style="background-color:{rowBg};border-top:1px solid #EFEAE0;">
                    <td style="padding:8px 10px;font-family:Consolas,monospace;font-size:12px;color:#57534E;">{enc(item.Sku)}</td>
                    <td style="padding:8px 10px;font-weight:600;color:#141413;">{enc(item.Name)}</td>
                    <td align="right" style="padding:8px 10px;font-weight:700;color:#141413;">{item.TotalSold.ToString("N0", ViCulture)}</td>
                    <td align="right" style="padding:8px 10px;font-weight:700;color:#047857;">{enc(FormatVnd(item.TotalRevenue))}</td>
                  </tr>
""");
                }
                sb.Append("""
                </tbody>
              </table>
""");
            }
            sb.Append("""
            </td>
          </tr>
""");

            // LOW STOCK PRODUCTS TABLE
            sb.Append("""
          <!-- LOW STOCK ALERTS -->
          <tr>
            <td style="padding:6px 24px 18px 24px;">
              <h2 style="margin:0 0 10px 0;font-size:15px;font-weight:800;color:#141413;border-bottom:1px solid #E7E0D3;padding-bottom:6px;">
                Cảnh Báo Sản Phẩm Sắp Hết Tồn (&le; Tồn Tối Thiểu)
              </h2>
""");
            if (snapshot.LowStockProducts.Count == 0)
            {
                sb.Append("""
              <p style="margin:0;font-size:13px;color:#047857;">Tất cả mặt hàng đều đang có mức tồn kho an toàn.</p>
""");
            }
            else
            {
                sb.Append("""
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="border-collapse:collapse;border:1px solid #E7E0D3;font-size:13px;">
                <thead>
                  <tr style="background-color:#F5F2EB;color:#141413;">
                    <th align="left" style="padding:9px 10px;font-size:11.5px;text-transform:uppercase;">SKU</th>
                    <th align="left" style="padding:9px 10px;font-size:11.5px;text-transform:uppercase;">Sản Phẩm</th>
                    <th align="right" style="padding:9px 10px;font-size:11.5px;text-transform:uppercase;">Tồn Hiện Tại</th>
                    <th align="right" style="padding:9px 10px;font-size:11.5px;text-transform:uppercase;">Định Mức Tối Thiểu</th>
                  </tr>
                </thead>
                <tbody>
""");
                for (int i = 0; i < snapshot.LowStockProducts.Count; i++)
                {
                    var item = snapshot.LowStockProducts[i];
                    var rowBg = i % 2 == 0 ? "#FFFFFF" : "#FFFBEB";
                    var qtyColor = item.StockQuantity <= 0 ? "#B91C1C" : "#B45309";
                    sb.Append($"""
                  <tr style="background-color:{rowBg};border-top:1px solid #EFEAE0;">
                    <td style="padding:8px 10px;font-family:Consolas,monospace;font-size:12px;color:#57534E;">{enc(item.Sku)}</td>
                    <td style="padding:8px 10px;font-weight:600;color:#141413;">{enc(item.Name)}</td>
                    <td align="right" style="padding:8px 10px;font-weight:800;color:{qtyColor};">{item.StockQuantity.ToString("N0", ViCulture)}</td>
                    <td align="right" style="padding:8px 10px;color:#57534E;">{item.MinStockLevel.ToString("N0", ViCulture)}</td>
                  </tr>
""");
                }
                sb.Append("""
                </tbody>
              </table>
""");
            }
            sb.Append("""
            </td>
          </tr>
""");

            // EXPIRING BATCHES TABLE
            sb.Append("""
          <!-- EXPIRING BATCHES <= 30 DAYS -->
          <tr>
            <td style="padding:6px 24px 22px 24px;">
              <h2 style="margin:0 0 10px 0;font-size:15px;font-weight:800;color:#141413;border-bottom:1px solid #E7E0D3;padding-bottom:6px;">
                Lô Hàng Sắp Hết Hạn (&le; 30 Ngày)
              </h2>
""");
            if (snapshot.ExpiringBatches.Count == 0)
            {
                sb.Append("""
              <p style="margin:0;font-size:13px;color:#047857;">Không có lô hàng nào cận hạn hoặc quá hạn trong vòng 30 ngày tới.</p>
""");
            }
            else
            {
                sb.Append("""
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="border-collapse:collapse;border:1px solid #E7E0D3;font-size:13px;">
                <thead>
                  <tr style="background-color:#F5F2EB;color:#141413;">
                    <th align="left" style="padding:9px 10px;font-size:11.5px;text-transform:uppercase;">Lô / SKU</th>
                    <th align="left" style="padding:9px 10px;font-size:11.5px;text-transform:uppercase;">Sản Phẩm</th>
                    <th align="right" style="padding:9px 10px;font-size:11.5px;text-transform:uppercase;">SL Tồn</th>
                    <th align="right" style="padding:9px 10px;font-size:11.5px;text-transform:uppercase;">Hạn Dùng</th>
                  </tr>
                </thead>
                <tbody>
""");
                for (int i = 0; i < snapshot.ExpiringBatches.Count; i++)
                {
                    var batch = snapshot.ExpiringBatches[i];
                    var rowBg = i % 2 == 0 ? "#FFFFFF" : "#FEF2F2";
                    var statusText = batch.DaysRemaining < 0
                        ? $"Quá hạn {Math.Abs(batch.DaysRemaining)} ngày"
                        : batch.DaysRemaining == 0
                            ? "Hết hạn hôm nay"
                            : $"Còn {batch.DaysRemaining} ngày";
                    var statusColor = batch.DaysRemaining <= 7 ? "#B91C1C" : "#B45309";
                    var batchLabel = string.IsNullOrWhiteSpace(batch.BatchNumber)
                        ? batch.Sku
                        : $"{batch.BatchNumber} ({batch.Sku})";
                    sb.Append($"""
                  <tr style="background-color:{rowBg};border-top:1px solid #EFEAE0;">
                    <td style="padding:8px 10px;font-family:Consolas,monospace;font-size:12px;color:#57534E;">{enc(batchLabel)}</td>
                    <td style="padding:8px 10px;font-weight:600;color:#141413;">{enc(batch.Name)}</td>
                    <td align="right" style="padding:8px 10px;font-weight:700;color:#141413;">{batch.Quantity.ToString("N0", ViCulture)}</td>
                    <td align="right" style="padding:8px 10px;font-weight:700;color:{statusColor};">{enc(batch.ExpiryDate.ToString("dd/MM/yyyy"))}<br/><span style="font-size:11px;font-weight:600;">{enc(statusText)}</span></td>
                  </tr>
""");
                }
                sb.Append("""
                </tbody>
              </table>
""");
            }
            sb.Append("""
            </td>
          </tr>

          <!-- FOOTER -->
          <tr>
            <td style="background-color:#F5F2EB;padding:16px 24px;border-top:1px solid #E7E0D3;font-size:12px;color:#78716C;text-align:center;">
              Email được tổng hợp và gửi tự động bởi <strong style="color:#141413;">
""");
            sb.Append(enc(string.IsNullOrWhiteSpace(senderName) ? "KhoXR Báo Cáo Tự Động" : senderName));
            sb.Append("""
</strong>.<br/>
              Vui lòng đăng nhập cổng quản trị KhoXR để xem chi tiết từng chứng từ và công nợ.
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>
""");

            return sb.ToString();
        }

        private static string FormatEncodedSummaryToSafeHtml(string rawText)
        {
            var encoded = WebUtility.HtmlEncode(rawText.Trim());
            encoded = BoldMarkdownRegex().Replace(encoded, "<strong>$1</strong>");
            encoded = encoded.Replace("\r\n", "\n").Replace("\n", "<br/>");
            return encoded;
        }
    }
}
