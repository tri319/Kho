namespace KhoBackend.Models
{
    public class Order
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public Customer? Customer { get; set; }
        
        public DateTime OrderDate { get; set; } = DateTime.UtcNow;
        public required string Status { get; set; } // 'PENDING', 'CONFIRMED', 'SHIPPED', 'COMPLETED', 'CANCELLED'
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; } = 0m; // Số tiền khách đã thanh toán
        public string? ShippingAddress { get; set; }
        public string? CreatedByName { get; set; } // Nhân viên tạo đơn

        // Proof of Delivery (POD) - Xác thực giao hàng qua Camera + GPS
        public string? DeliveryProofImageUrl { get; set; }
        public double? DeliveryLatitude { get; set; }
        public double? DeliveryLongitude { get; set; }
        public double? DeliveryAccuracyMeters { get; set; }
        public string? DeliveryAddressNote { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public string? DeliveredByName { get; set; }
        public DateTime? HoldExpiresAt { get; set; }

        public List<OrderItem> OrderItems { get; set; } = new();
        public List<OrderPayment> Payments { get; set; } = new();
        public List<OrderReturn> Returns { get; set; } = new();
    }

    public class OrderItem
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public Order? Order { get; set; }
        
        public int ProductId { get; set; }
        public Product? Product { get; set; }
        
        public int Quantity { get; set; }
        public decimal Price { get; set; }
        public decimal CostPrice { get; set; } = 0m; // Giá vốn tại thời điểm bán
    }
}
