namespace KhoBackend.DTOs.Dashboard
{
    public class DashboardRevenuePointDto
    {
        public string Date { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string DayOfWeek { get; set; } = string.Empty;
        public decimal Revenue { get; set; }
        public int OrderCount { get; set; }
    }

    public class DashboardUrgentProductDto
    {
        public int Id { get; set; }
        public string Sku { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int StockQuantity { get; set; }
        public int MinStockLevel { get; set; }
        public decimal Price { get; set; }
        public decimal CostPrice { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? RemainingDays { get; set; }
        public bool IsExpired { get; set; }
        public bool IsExpiringSoon { get; set; }
        public int DaysInStock { get; set; }
    }

    public class DashboardRecentOrderDto
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string? CustomerPhone { get; set; }
        public DateTime OrderDate { get; set; }
        public string Status { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
    }

    public class DashboardCategoryStockDto
    {
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int ProductCount { get; set; }
        public int TotalStockQuantity { get; set; }
        public decimal TotalInventoryCostValue { get; set; }
    }

    public class DashboardTopSellingItemDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string ProductSku { get; set; } = string.Empty;
        public int TotalSold { get; set; }
        public decimal TotalRevenue { get; set; }
    }

    public class DashboardSummaryDto
    {
        // Chỉ số KPI Sản phẩm & Tồn kho
        public int TotalProducts { get; set; }
        public int TotalStockQuantity { get; set; }
        public decimal TotalInventoryValue { get; set; }
        public decimal TotalInventoryCostValue { get; set; }
        public int LowStockCount { get; set; }
        public int ExpiringSoonCount { get; set; }
        public int ExpiredCount { get; set; }
        public int ExpiringOrExpiredCount { get; set; }
        public int AgingStockCount { get; set; }

        // Chỉ số KPI Đơn hàng & Tài chính
        public int TotalOrders { get; set; }
        public int CompletedOrders { get; set; }
        public int PendingOrders { get; set; }
        public int CancelledOrders { get; set; }
        public int TotalCustomers { get; set; }

        public decimal TotalRevenue { get; set; }
        public decimal CompletedRevenue { get; set; }
        public decimal TotalPaidAmount { get; set; }
        public decimal TotalCustomerDebt { get; set; }
        public int DebtOrdersCount { get; set; }
        public decimal TotalCostOfGoodsSold { get; set; }
        public decimal GrossProfit { get; set; }
        public decimal ProfitMargin { get; set; }

        // Dữ liệu biểu đồ doanh thu đã GROUP BY sẵn trên SQL Server
        public List<DashboardRevenuePointDto> RevenueChartPoints { get; set; } = new();

        // Phân bổ tồn kho theo danh mục
        public List<DashboardCategoryStockDto> CategoryStockDistribution { get; set; } = new();

        // Top 5 bán chạy & TOP 8 cảnh báo / đơn hàng mới nhất
        public List<DashboardTopSellingItemDto> TopSellingProducts { get; set; } = new();
        public List<DashboardUrgentProductDto> LowStockUrgentProducts { get; set; } = new();
        public List<DashboardUrgentProductDto> ExpiringUrgentProducts { get; set; } = new();
        public List<DashboardUrgentProductDto> AgingUrgentProducts { get; set; } = new();
        public List<DashboardRecentOrderDto> RecentOrders { get; set; } = new();
    }
}
