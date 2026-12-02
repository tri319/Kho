using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class Product
    {
        public int Id { get; set; }
        public required string Sku { get; set; }
        public required string Name { get; set; }
        public int CategoryId { get; set; }
        public decimal Price { get; set; }
        public decimal CostPrice { get; set; } = 0m; // Giá vốn / Giá nhập
        public string? ImageUrl { get; set; }
        public int StockQuantity { get; set; } = 0;
        public int MinStockLevel { get; set; } = 0;
        public DateTime? ExpiryDate { get; set; } // Hạn sử dụng (nếu là thực phẩm / hàng date)
        public DateTime? ManufacturingDate { get; set; } // Ngày sản xuất
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [Timestamp]
        public byte[]? RowVersion { get; set; }
    }
}
