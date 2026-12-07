using KhoBackend.DTOs.Catalog;
using KhoBackend.DTOs.Partners;

namespace KhoBackend.DTOs.Inventory
{
    public class InventoryFilterDto
    {
        public int? Page { get; set; }
        public int? PageSize { get; set; }
        public string? Type { get; set; }
    }

    public class InventoryPagedQueryDto : KhoBackend.DTOs.Common.PaginationQueryDto
    {
        public string? Type { get; set; }
        public int? ProductId { get; set; }
        public int? SupplierId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
    }

    public class InventoryTransactionDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public ProductDto? Product { get; set; }
        public string Type { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public DateTime TransactionDate { get; set; }
        public int? ReferenceId { get; set; }
        public string? ReferenceType { get; set; }
        public int? SupplierId { get; set; }
        public SupplierDto? Supplier { get; set; }
        public string? Note { get; set; }
        public string? CreatedByName { get; set; }
        public int? VoucherId { get; set; }
        public string? VoucherNumber { get; set; }
        public string? Unit { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineTotal { get; set; }
        public string? WarehouseName { get; set; }
        public string? PartnerName { get; set; }
        public string? DelivererName { get; set; }
        public string? WarehouseKeeperName { get; set; }
        public string? ReceiverName { get; set; }
        public string? AccountantName { get; set; }
        public string? ManagerName { get; set; }
    }

    public class CreateInventoryTransactionDto
    {
        public int ProductId { get; set; }
        public string Type { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public int? ReferenceId { get; set; }
        public string? ReferenceType { get; set; }
        public int? SupplierId { get; set; }
        public string? Note { get; set; }
        public string? CreatedByName { get; set; }
        public int? VoucherId { get; set; }
        public string? VoucherNumber { get; set; }
        public string? Unit { get; set; }
        public decimal UnitPrice { get; set; }
        public string? WarehouseName { get; set; }
        public string? PartnerName { get; set; }
        public string? DelivererName { get; set; }
        public string? WarehouseKeeperName { get; set; }
        public string? ReceiverName { get; set; }
        public string? AccountantName { get; set; }
        public string? ManagerName { get; set; }
        public string? BatchNumber { get; set; }
        public DateTime? ManufacturingDate { get; set; }
        public DateTime? ExpiryDate { get; set; }
    }

    public class VoucherItemRequestDto
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
        public string? Unit { get; set; }
        public decimal UnitPrice { get; set; }
        public string? Note { get; set; }
        public string? BatchNumber { get; set; }
        public DateTime? ManufacturingDate { get; set; }
        public DateTime? ExpiryDate { get; set; }
    }

    public class CreateVoucherRequestDto
    {
        public string? VoucherNumber { get; set; }
        public string Type { get; set; } = string.Empty;
        public DateTime? VoucherDate { get; set; }
        public string? WarehouseName { get; set; }
        public int? SupplierId { get; set; }
        public int? CustomerId { get; set; }
        public string? PartnerName { get; set; }
        public string? DelivererName { get; set; }
        public string? WarehouseKeeperName { get; set; }
        public string? ReceiverName { get; set; }
        public string? AccountantName { get; set; }
        public string? ManagerName { get; set; }
        public string? Note { get; set; }
        public List<VoucherItemRequestDto> Items { get; set; } = new();
    }

    public class InventoryVoucherDto
    {
        public int Id { get; set; }
        public string VoucherNumber { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public DateTime VoucherDate { get; set; }
        public string? WarehouseName { get; set; }
        public int? SupplierId { get; set; }
        public SupplierDto? Supplier { get; set; }
        public int? CustomerId { get; set; }
        public CustomerDto? Customer { get; set; }
        public string? PartnerName { get; set; }
        public string? DelivererName { get; set; }
        public string? WarehouseKeeperName { get; set; }
        public string? ReceiverName { get; set; }
        public string? AccountantName { get; set; }
        public string? ManagerName { get; set; }
        public string? CreatedByName { get; set; }
        public string? Note { get; set; }
        public int TotalQuantity { get; set; }
        public decimal TotalAmount { get; set; }
        public List<InventoryTransactionDto> Items { get; set; } = new();
    }

    public class NextVoucherNumberDto
    {
        public string VoucherNumber { get; set; } = string.Empty;
    }
}
