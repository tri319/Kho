using System.Text.Json;

namespace KhoBackend.Data
{
    internal sealed class SeedUserItem
    {
        public string Email { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = "Employee";
        public string? Password { get; set; }
        public int CreatedDaysAgo { get; set; }
        public bool IsBootstrapAdmin { get; set; }
    }

    internal sealed class SeedCategoryItem
    {
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    internal sealed class SeedPartnerItem
    {
        public string Name { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
    }

    internal sealed class SeedProductItem
    {
        public string Sku { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string CategoryKey { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal CostPrice { get; set; }
        public int MinStockLevel { get; set; }
        public int? InitialImportQty { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
        public int? ManufacturingOffsetDays { get; set; }
        public int? ExpiryOffsetDays { get; set; }
        public int CreatedOffsetDays { get; set; }
    }

    internal sealed class SeedRestockItem
    {
        public string Sku { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public int DaysAgo { get; set; }
    }

    internal sealed class SeedOrderLineItem
    {
        public string Sku { get; set; } = string.Empty;
        public int Quantity { get; set; }
    }

    internal sealed class SeedOrderItem
    {
        public int CustomerIndex { get; set; }
        public int DaysAgo { get; set; }
        public int HoursAgo { get; set; }
        public string Status { get; set; } = "COMPLETED";
        public List<SeedOrderLineItem> Items { get; set; } = new();
    }

    internal sealed class SeedAdjustmentItem
    {
        public string Sku { get; set; } = string.Empty;
        public int DiffQuantity { get; set; }
        public int DaysAgo { get; set; }
        public string Note { get; set; } = string.Empty;
    }

    internal sealed class SeedDemoOperations
    {
        public List<SeedRestockItem> RestockImports { get; set; } = new();
        public List<SeedOrderItem> Orders { get; set; } = new();
        public List<SeedAdjustmentItem> Adjustments { get; set; } = new();
    }

    internal static class SeedDataLoader
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public static async Task<T?> LoadAsync<T>(string fileName)
        {
            var basePath = Path.Combine(AppContext.BaseDirectory, "Data", "SeedData", fileName);
            if (!File.Exists(basePath))
            {
                basePath = Path.Combine(Directory.GetCurrentDirectory(), "Data", "SeedData", fileName);
            }
            if (!File.Exists(basePath))
            {
                return default;
            }

            await using var stream = File.OpenRead(basePath);
            return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions);
        }
    }
}
