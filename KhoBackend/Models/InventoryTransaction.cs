using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class InventoryTransaction
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public Product? Product { get; set; }

        public required string Type { get; set; } // 'IN', 'OUT', 'ADJUST'
        public int Quantity { get; set; }
        public DateTime TransactionDate { get; set; } = DateTime.UtcNow;

        public int? ReferenceId { get; set; }

        [MaxLength(32)]
        public string? ReferenceType { get; set; } // 'ORDER', 'VOUCHER', 'ADJUSTMENT', 'EXPIRED_HOLD'

        public int? SupplierId { get; set; }
        public Supplier? Supplier { get; set; }

        public string? Note { get; set; }
        public string? CreatedByName { get; set; } // Nhân viên thực hiện phiếu kho

        // --- Thông tin chứng từ đầy đủ theo mẫu Phiếu Nhập / Xuất Kho ---
        public int? VoucherId { get; set; }
        public InventoryVoucher? Voucher { get; set; }
        public string? VoucherNumber { get; set; }
        public string? Unit { get; set; } = "Cái"; // ĐVT
        public decimal UnitPrice { get; set; } = 0m;   // Đơn giá nhập / xuất
        public decimal LineTotal { get; set; } = 0m;   // Thành tiền (Quantity * UnitPrice)

        public string? WarehouseName { get; set; }
        public string? PartnerName { get; set; }
        public string? DelivererName { get; set; }
        public string? WarehouseKeeperName { get; set; }
        public string? ReceiverName { get; set; }
        public string? AccountantName { get; set; }
        public string? ManagerName { get; set; }
    }
}
