using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class InventoryVoucher
    {
        public int Id { get; set; }

        [MaxLength(50)]
        public string VoucherNumber { get; set; } = string.Empty; // VD: 0000001

        public required string Type { get; set; } // 'IN', 'OUT', 'ADJUST'

        public DateTime VoucherDate { get; set; } = DateTime.UtcNow;

        public string? WarehouseName { get; set; } = "Kho chính";

        public int? SupplierId { get; set; }
        public Supplier? Supplier { get; set; }

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public string? PartnerName { get; set; } // Tên Nhà cung cấp (IN) hoặc Khách hàng / Nơi nhận (OUT)

        public string? DelivererName { get; set; }        // Người giao
        public string? WarehouseKeeperName { get; set; }  // Thủ kho
        public string? ReceiverName { get; set; }         // Người nhận
        public string? AccountantName { get; set; }       // Kế toán
        public string? ManagerName { get; set; }          // Quản lý / Quản lý kho
        public string? CreatedByName { get; set; }        // Nhân viên lập trên hệ thống

        public string? Note { get; set; }

        public int TotalQuantity { get; set; } = 0;
        public decimal TotalAmount { get; set; } = 0m;

        public List<InventoryTransaction> Items { get; set; } = new();
    }
}
