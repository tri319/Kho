using System.Globalization;
using System.Text;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Chat;
using KhoBackend.DTOs.Common;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Copilot.Modules
{
    internal static class ProductAutoFillHelper
    {
        public static async Task<ServiceResult<ProductAutoFillResponseDto>> AutoFillProductAsync(
            AppDbContext context,
            ILlmGatewayService llmGateway,
            ProductAutoFillRequestDto request)
        {
            var name = (request?.ProductName ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                return ServiceResult<ProductAutoFillResponseDto>.Fail(400, "Vui lòng nhập Tên sản phẩm để AI gợi ý.");
            }

            var categories = await context.Categories.AsNoTracking()
                .Select(c => new { c.Id, c.Name })
                .ToListAsync();
            var existingProducts = await context.Products.AsNoTracking()
                .Select(p => new { p.Sku, p.Name, p.CategoryId, p.Price, p.CostPrice, p.ExpiryDate })
                .ToListAsync();

            var existingSkus = new HashSet<string>(
                existingProducts.Select(p => (p.Sku ?? string.Empty).Trim().ToUpperInvariant()),
                StringComparer.OrdinalIgnoreCase);

            var fallback = BuildRuleBasedAutoFill(
                name,
                request?.CurrentCategoryName,
                request?.ImportPrice,
                categories.Select(c => (c.Id, c.Name)).ToList(),
                existingProducts.Select(p => (p.Sku, p.Name, p.CategoryId, p.Price)).ToList(),
                existingSkus);

            var catJson = string.Join(", ", categories.Select(c => $"{c.Id}:{c.Name}"));
            var sampleRef = string.Join("; ", existingProducts.Take(12).Select(p => $"[{p.Sku}] {p.Name}={p.Price:N0}đ"));

            var sysPrompt =
                "Bạn là hệ thống chuẩn hóa dữ liệu kho hàng KhoXR. " +
                "Hãy trả về DUY NHẤT 1 JSON object hợp lệ (không giải thích thêm, không bọc markdown) với đúng các khóa: " +
                "suggestedSku (chữ hoa không dấu nối gạch ngang, duy nhất), suggestedCategoryId (int khớp danh sách danh mục), " +
                "suggestedUnit (Cái/Hộp/Chai/Lon/Túi/Kg/Bộ), suggestedPrice (số VNĐ hợp lý, bội số 1000), " +
                "suggestedShelfLifeDays (số nguyên ngày hạn dùng nếu là thực phẩm/đồ uống/mỹ phẩm, ngược lại null), " +
                "suggestedDescription (mô tả bán hàng tiếng Việt 1-2 câu súc tích).";

            var userPrompt =
                $"Tên sản phẩm mới: {name}\n" +
                $"Danh mục gợi ý hiện tại: {request?.CurrentCategoryName ?? "Chưa chọn"}\n" +
                $"Giá nhập (nếu có): {(request?.ImportPrice.HasValue == true && request.ImportPrice.Value > 0 ? request.ImportPrice.Value.ToString("N0") + "đ" : "Chưa nhập")}\n" +
                $"Danh mục sẵn có trong SQL Server (Id:Name): {catJson}\n" +
                $"Mẫu sản phẩm & SKU hiện có: {sampleRef}\n" +
                $"Danh sách SKU đã tồn tại cần tránh trùng: {string.Join(",", existingSkus.Take(40))}";

            var llmResult = await llmGateway.GenerateAsync(sysPrompt, userPrompt, maxOutputTokens: 500);
            if (llmResult.Success && TryParseAutoFillJson(llmResult.Content, out var parsed))
            {
                var matchedCat = categories.FirstOrDefault(c => c.Id == parsed.SuggestedCategoryId)
                    ?? categories.FirstOrDefault(c => c.Id == fallback.SuggestedCategoryId)
                    ?? categories.FirstOrDefault();

                var uniqueSku = EnsureUniqueSku(
                    string.IsNullOrWhiteSpace(parsed.SuggestedSku) ? fallback.SuggestedSku : parsed.SuggestedSku,
                    existingSkus);

                var price = parsed.SuggestedPrice > 0m
                    ? Math.Round(parsed.SuggestedPrice, 2)
                    : fallback.SuggestedPrice;

                return ServiceResult<ProductAutoFillResponseDto>.Ok(new ProductAutoFillResponseDto
                {
                    SuggestedSku = uniqueSku,
                    SuggestedCategoryId = matchedCat?.Id ?? fallback.SuggestedCategoryId,
                    SuggestedCategoryName = matchedCat?.Name ?? fallback.SuggestedCategoryName,
                    SuggestedUnit = string.IsNullOrWhiteSpace(parsed.SuggestedUnit) ? fallback.SuggestedUnit : parsed.SuggestedUnit.Trim(),
                    SuggestedPrice = price,
                    SuggestedShelfLifeDays = parsed.SuggestedShelfLifeDays ?? fallback.SuggestedShelfLifeDays,
                    SuggestedDescription = string.IsNullOrWhiteSpace(parsed.SuggestedDescription) ? fallback.SuggestedDescription : parsed.SuggestedDescription.Trim(),
                    UsedLiveAi = true,
                    ModelUsed = llmResult.ModelUsed
                });
            }

            return ServiceResult<ProductAutoFillResponseDto>.Ok(fallback);
        }

        private static ProductAutoFillResponseDto BuildRuleBasedAutoFill(
            string name,
            string? currentCategoryName,
            decimal? importPrice,
            List<(int Id, string Name)> categories,
            List<(string Sku, string Name, int CategoryId, decimal Price)> existingProducts,
            HashSet<string> existingSkus)
        {
            var lower = RemoveDiacritics(name).ToLowerInvariant();
            var matchedCat = categories.FirstOrDefault(c =>
                !string.IsNullOrWhiteSpace(currentCategoryName) &&
                RemoveDiacritics(c.Name).Contains(RemoveDiacritics(currentCategoryName), StringComparison.OrdinalIgnoreCase));

            if (matchedCat.Id == 0)
            {
                if (ContainsAny(lower, "tra", "ca phe", "sua", "nuoc", "banh", "keo", "mi", "gao", "thuc pham", "do uong"))
                    matchedCat = categories.FirstOrDefault(c => ContainsAny(RemoveDiacritics(c.Name).ToLowerInvariant(), "thuc pham", "do uong", "tieu dung"));
                else if (ContainsAny(lower, "laptop", "dien thoai", "iphone", "chuot", "ban phim", "tai nghe", "sac", "man hinh", "cap"))
                    matchedCat = categories.FirstOrDefault(c => ContainsAny(RemoveDiacritics(c.Name).ToLowerInvariant(), "dien tu", "cong nghe", "phu kien"));
                else if (ContainsAny(lower, "may khoan", "kim", "bua", "den", "noi", "bep", "gia dung"))
                    matchedCat = categories.FirstOrDefault(c => ContainsAny(RemoveDiacritics(c.Name).ToLowerInvariant(), "gia dung", "thiet bi", "co khi"));
            }

            if (matchedCat.Id == 0 && categories.Count > 0) matchedCat = categories.First();

            var unit = "Cái";
            if (ContainsAny(lower, "chai", "ml", "lit", "nuoc", "tra")) unit = "Chai";
            else if (ContainsAny(lower, "lon")) unit = "Lon";
            else if (ContainsAny(lower, "hop", "sua", "banh")) unit = "Hộp";
            else if (ContainsAny(lower, "tui", "bich", "goi")) unit = "Túi";
            else if (ContainsAny(lower, "kg", "gam")) unit = "Kg";
            else if (ContainsAny(lower, "bo", "combo")) unit = "Bộ";

            int? shelfDays = ContainsAny(lower, "tra", "sua", "nuoc", "ca phe", "banh", "keo", "thuc pham", "gao", "mi", "my pham", "kem")
                ? (ContainsAny(lower, "sua tuoi", "banh tuoi") ? 30 : 180)
                : null;

            decimal price;
            if (importPrice.HasValue && importPrice.Value > 0m)
            {
                price = Math.Ceiling((importPrice.Value * 1.28m) / 1000m) * 1000m;
            }
            else
            {
                var sameCatPrices = existingProducts
                    .Where(p => p.CategoryId == matchedCat.Id && p.Price > 0m)
                    .Select(p => p.Price)
                    .OrderBy(p => p)
                    .ToList();
                price = sameCatPrices.Count > 0
                    ? Math.Round(sameCatPrices[sameCatPrices.Count / 2] / 1000m) * 1000m
                    : (shelfDays.HasValue ? 25000m : 199000m);
            }

            var prefix = BuildCategoryPrefix(matchedCat.Name);
            var slugTokens = RemoveDiacritics(name)
                .ToUpperInvariant()
                .Split(new[] { ' ', '-', '_', '/', ',', '.' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(t => new string(t.Where(char.IsLetterOrDigit).ToArray()))
                .Where(t => t.Length > 0)
                .Take(3);
            var uniqueSku = EnsureUniqueSku($"{prefix}-{string.Join("-", slugTokens)}", existingSkus);

            var desc = shelfDays.HasValue
                ? $"{name} chính hãng, đóng gói quy cách {unit}, bảo quản nơi khô ráo thoáng mát."
                : $"{name} chất lượng cao, quy cách {unit}, sẵn sàng xuất kho giao nhanh toàn quốc.";

            return new ProductAutoFillResponseDto
            {
                SuggestedSku = uniqueSku,
                SuggestedCategoryId = matchedCat.Id,
                SuggestedCategoryName = string.IsNullOrEmpty(matchedCat.Name) ? "Danh mục chung" : matchedCat.Name,
                SuggestedUnit = unit,
                SuggestedPrice = price,
                SuggestedShelfLifeDays = shelfDays,
                SuggestedDescription = desc,
                UsedLiveAi = false,
                ModelUsed = "SQL-Rule-AutoFill"
            };
        }

        private static bool TryParseAutoFillJson(string raw, out ProductAutoFillResponseDto parsed)
        {
            parsed = new ProductAutoFillResponseDto();
            try
            {
                var cleaned = raw.Trim();
                if (cleaned.StartsWith("```"))
                {
                    var firstNewline = cleaned.IndexOf('\n');
                    if (firstNewline >= 0) cleaned = cleaned[(firstNewline + 1)..];
                    var lastFence = cleaned.LastIndexOf("```", StringComparison.Ordinal);
                    if (lastFence >= 0) cleaned = cleaned[..lastFence];
                    cleaned = cleaned.Trim();
                }

                var result = JsonSerializer.Deserialize<ProductAutoFillResponseDto>(cleaned, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                if (result == null) return false;
                parsed = result;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string EnsureUniqueSku(string rawSku, HashSet<string> existingSkus)
        {
            var clean = RemoveDiacritics(rawSku).ToUpperInvariant().Replace(" ", "-");
            var sb = new StringBuilder();
            foreach (var ch in clean)
            {
                if (char.IsLetterOrDigit(ch) || ch == '-') sb.Append(ch);
            }
            var baseCode = sb.ToString().Trim('-');
            if (string.IsNullOrWhiteSpace(baseCode)) baseCode = "SP-NEW";
            if (baseCode.Length > 28) baseCode = baseCode[..28].Trim('-');

            if (!existingSkus.Contains(baseCode)) return baseCode;

            for (var i = 2; i <= 999; i++)
            {
                var candidate = $"{baseCode}-{i:D2}";
                if (!existingSkus.Contains(candidate)) return candidate;
            }
            return $"{baseCode}-{DateTime.UtcNow:HHmmss}";
        }

        private static string BuildCategoryPrefix(string? catName)
        {
            var clean = RemoveDiacritics(catName ?? string.Empty).ToLowerInvariant();
            if (clean.Contains("thuc pham") || clean.Contains("do uong")) return "FOOD";
            if (clean.Contains("dien tu") || clean.Contains("cong nghe")) return "TECH";
            if (clean.Contains("gia dung")) return "HOME";
            if (clean.Contains("thoi trang")) return "FASH";
            return "KHO";
        }

        private static bool ContainsAny(string text, params string[] keywords)
            => keywords.Any(k => text.Contains(k, StringComparison.Ordinal));

        private static string RemoveDiacritics(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var normalized = text.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(normalized.Length);
            foreach (var ch in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }
    }
}
