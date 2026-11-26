namespace KhoBackend.Models
{
    public class Product
    {
        public int Id { get; set; }
        public required string Sku { get; set; }
        public required string Name { get; set; }
        public int CategoryId { get; set; }
        public double Price { get; set; }
        public double CostPrice { get; set; } = 0; // Giá vốn / Giá nhập
        public string? ImageUrl { get; set; }
        public int StockQuantity { get; set; } = 0;
        public int MinStockLevel { get; set; } = 0;
        public DateTime? ExpiryDate { get; set; } // Hạn sử dụng (nếu là thực phẩm / hàng date)
        public DateTime? ManufacturingDate { get; set; } // Ngày sản xuất
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
