using KhoBackend.Data;
using KhoBackend.DTOs.Chat;
using KhoBackend.DTOs.Common;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Copilot.Modules
{
    internal static class RestockAndUpsellHelper
    {
        public static async Task<ServiceResult<RestockDraftSuggestionResponseDto>> SuggestRestockDraftAsync(
            AppDbContext context,
            ILlmGatewayService llmGateway,
            RestockDraftRequestDto? request,
            bool isPrivilegedFinancial = true)
        {
            var targetDays = Math.Clamp(request?.TargetDays ?? 14, 7, 60);
            var maxItems = Math.Clamp(request?.MaxItems ?? 10, 1, 25);
            var since30Utc = DateTime.UtcNow.AddDays(-30);

            var products = await context.Products.AsNoTracking()
                .Select(p => new { p.Id, p.Sku, p.Name, p.StockQuantity, p.MinStockLevel, p.CostPrice, p.Price })
                .ToListAsync();

            var soldRows = await context.OrderItems.AsNoTracking()
                .Where(oi => oi.Order != null && oi.Order.OrderDate >= since30Utc && oi.Order.Status != "CANCELLED")
                .GroupBy(oi => oi.ProductId)
                .Select(g => new { ProductId = g.Key, Qty = g.Sum(x => x.Quantity) })
                .ToListAsync();
            var soldMap = soldRows.ToDictionary(x => x.ProductId, x => x.Qty);

            var recentInTx = await context.InventoryTransactions.AsNoTracking()
                .Include(t => t.Voucher)
                .Where(t => t.Type == "IN" && t.UnitPrice > 0)
                .OrderByDescending(t => t.TransactionDate)
                .Select(t => new { t.ProductId, t.UnitPrice, SupplierId = t.Voucher != null ? t.Voucher.SupplierId : t.SupplierId })
                .ToListAsync();

            var latestInMap = recentInTx
                .GroupBy(x => x.ProductId)
                .ToDictionary(g => g.Key, g => g.First());

            var draftItems = new List<RestockDraftItemDto>();
            foreach (var p in products)
            {
                var sold30 = soldMap.GetValueOrDefault(p.Id, 0);
                var avgDaily = Math.Round(sold30 / 30m, 2);
                var targetStock = Math.Max(p.MinStockLevel * 2, (int)Math.Ceiling(avgDaily * targetDays));
                var daysLeft = avgDaily > 0m ? p.StockQuantity / avgDaily : 999m;

                if (p.StockQuantity <= p.MinStockLevel || (avgDaily > 0m && daysLeft < targetDays))
                {
                    var suggestedQty = Math.Max(5, targetStock - p.StockQuantity);
                    var latestIn = latestInMap.GetValueOrDefault(p.Id);
                    var unitPrice = isPrivilegedFinancial
                        ? (latestIn != null && latestIn.UnitPrice > 0m
                            ? latestIn.UnitPrice
                            : (p.CostPrice > 0m ? p.CostPrice : Math.Round(p.Price * 0.78m, 0)))
                        : 0m;

                    var reason = p.StockQuantity <= p.MinStockLevel
                        ? $"Tồn ({p.StockQuantity}) <= định mức ({p.MinStockLevel})"
                        : $"Đủ bán ~{Math.Round(daysLeft, 1)} ngày (bán {avgDaily}/ngày)";

                    draftItems.Add(new RestockDraftItemDto
                    {
                        ProductId = p.Id,
                        Sku = p.Sku,
                        ProductName = p.Name,
                        CurrentStock = p.StockQuantity,
                        AvgDailySales = avgDaily,
                        SuggestedQuantity = suggestedQty,
                        SuggestedUnitPrice = unitPrice,
                        PreferredSupplierId = latestIn?.SupplierId,
                        Reason = reason
                    });
                }
            }

            var ordered = draftItems
                .OrderBy(i => i.CurrentStock <= 0 ? 0 : 1)
                .ThenByDescending(i => i.AvgDailySales)
                .ThenBy(i => i.CurrentStock)
                .Take(maxItems)
                .ToList();

            var advice = ordered.Count == 0
                ? "Tất cả mặt hàng hiện đang ở mức tồn kho an toàn, chưa phát sinh nhu cầu nhập gấp."
                : $"Đề xuất nhập bổ sung {ordered.Count} mặt hàng cho chu kỳ {targetDays} ngày tới (ưu tiên các mã chạm ngưỡng hoặc tốc độ tiêu thụ cao).";

            var llmResult = ordered.Count > 0
                ? await llmGateway.GenerateAsync(
                    "Bạn là cố vấn thu mua KhoXR. Hãy viết đúng 2 câu ngắn bằng tiếng Việt tóm tắt ưu tiên nhập kho dựa trên danh sách sản phẩm dưới đây.",
                    string.Join("\n", ordered.Select(x => $"- {x.Sku} {x.ProductName}: Tồn {x.CurrentStock}, Gợi ý nhập {x.SuggestedQuantity}, Lý do: {x.Reason}")),
                    maxOutputTokens: 200)
                : new LlmGatewayResult { Success = false };

            return ServiceResult<RestockDraftSuggestionResponseDto>.Ok(new RestockDraftSuggestionResponseDto
            {
                Advice = llmResult.Success ? llmResult.Content : advice,
                UsedLiveAi = llmResult.Success,
                ModelUsed = llmResult.Success ? llmResult.ModelUsed : "SQL-Restock-Engine",
                Items = ordered
            });
        }

        public static async Task<ServiceResult<OrderUpsellResponseDto>> SuggestOrderUpsellAsync(
            AppDbContext context,
            OrderUpsellRequestDto request)
        {
            var cartIds = request?.CartProductIds?.Where(id => id > 0).Distinct().ToHashSet() ?? new HashSet<int>();
            var todayUtc = DateTime.UtcNow.Date;

            var eligibleProducts = await context.Products.AsNoTracking()
                .Where(p => p.StockQuantity > 0
                    && !cartIds.Contains(p.Id)
                    && (p.ExpiryDate == null || p.ExpiryDate >= todayUtc))
                .Select(p => new { p.Id, p.Sku, p.Name, p.Price, p.StockQuantity, p.CategoryId, p.ExpiryDate })
                .ToListAsync();

            var eligibleMap = eligibleProducts.ToDictionary(p => p.Id);
            var scores = new Dictionary<int, (int Score, string Reason)>();

            if (cartIds.Count > 0)
            {
                var relatedOrderIds = await context.OrderItems.AsNoTracking()
                    .Where(oi => cartIds.Contains(oi.ProductId))
                    .Select(oi => oi.OrderId)
                    .Distinct()
                    .Take(100)
                    .ToListAsync();

                if (relatedOrderIds.Count > 0)
                {
                    var coBought = await context.OrderItems.AsNoTracking()
                        .Where(oi => relatedOrderIds.Contains(oi.OrderId) && !cartIds.Contains(oi.ProductId))
                        .GroupBy(oi => oi.ProductId)
                        .Select(g => new { ProductId = g.Key, Count = g.Count() })
                        .OrderByDescending(x => x.Count)
                        .Take(10)
                        .ToListAsync();

                    foreach (var cb in coBought)
                    {
                        if (eligibleMap.ContainsKey(cb.ProductId))
                        {
                            scores[cb.ProductId] = (cb.Count * 10, "Khách thường mua kèm sản phẩm này");
                        }
                    }
                }
            }

            if (request?.CustomerId.HasValue == true && request.CustomerId.Value > 0)
            {
                var custFavs = await context.OrderItems.AsNoTracking()
                    .Where(oi => oi.Order != null && oi.Order.CustomerId == request.CustomerId.Value && oi.Order.Status != "CANCELLED" && !cartIds.Contains(oi.ProductId))
                    .GroupBy(oi => oi.ProductId)
                    .Select(g => new { ProductId = g.Key, Qty = g.Sum(x => x.Quantity) })
                    .OrderByDescending(x => x.Qty)
                    .Take(5)
                    .ToListAsync();

                foreach (var cf in custFavs)
                {
                    if (eligibleMap.ContainsKey(cf.ProductId))
                    {
                        var curScore = scores.TryGetValue(cf.ProductId, out var existing) ? existing.Score : 0;
                        scores[cf.ProductId] = (curScore + 8 + cf.Qty, "Sản phẩm khách quen hay đặt mua");
                    }
                }
            }

            foreach (var p in eligibleProducts.OrderByDescending(x => x.StockQuantity))
            {
                if (!scores.ContainsKey(p.Id))
                {
                    var reason = p.ExpiryDate.HasValue && p.ExpiryDate.Value.Date <= todayUtc.AddDays(30)
                        ? "Ưu đãi tốt, hàng mới sẵn kho giao ngay"
                        : "Bán chạy sẵn kho, dễ chốt kèm đơn";
                    scores[p.Id] = (1, reason);
                }
            }

            var topPick = scores
                .OrderByDescending(kv => kv.Value.Score)
                .Take(4)
                .Select(kv =>
                {
                    var p = eligibleMap[kv.Key];
                    return new OrderUpsellItemDto
                    {
                        ProductId = p.Id,
                        ProductName = p.Name,
                        Sku = p.Sku,
                        Price = p.Price,
                        AvailableStock = p.StockQuantity,
                        ShortPitch = kv.Value.Reason
                    };
                })
                .ToList();

            return ServiceResult<OrderUpsellResponseDto>.Ok(new OrderUpsellResponseDto
            {
                UsedLiveAi = false,
                ModelUsed = "SQL-Basket-Affinity",
                Suggestions = topPick
            });
        }
    }
}
