using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Catalog;
using KhoBackend.DTOs.Inventory;
using KhoBackend.DTOs.Orders;
using KhoBackend.DTOs.Partners;
using KhoBackend.Models;

namespace KhoBackend.Services.Implementations
{
    internal static class DtoMapper
    {
        public static UserResponseDto ToUserDto(User user) => new()
        {
            Id = user.Id,
            Email = user.Email,
            Name = user.Name,
            Role = user.Role,
            PictureUrl = user.PictureUrl,
            HasPassword = !string.IsNullOrEmpty(user.PasswordHash),
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt
        };

        public static CategoryDto ToCategoryDto(Category c) => new()
        {
            Id = c.Id,
            Name = c.Name,
            Description = c.Description
        };

        public static ProductDto ToProductDto(Product p) => new()
        {
            Id = p.Id,
            Sku = p.Sku,
            Name = p.Name,
            CategoryId = p.CategoryId,
            Price = p.Price,
            CostPrice = p.CostPrice,
            ImageUrl = p.ImageUrl,
            StockQuantity = p.StockQuantity,
            MinStockLevel = p.MinStockLevel,
            ExpiryDate = p.ExpiryDate,
            ManufacturingDate = p.ManufacturingDate,
            CreatedAt = p.CreatedAt
        };

        public static CustomerDto ToCustomerDto(Customer c) => new()
        {
            Id = c.Id,
            Name = c.Name,
            Phone = c.Phone,
            Address = c.Address,
            Email = c.Email,
            TotalPurchased = c.TotalPurchased
        };

        public static SupplierDto ToSupplierDto(Supplier s) => new()
        {
            Id = s.Id,
            Name = s.Name,
            Phone = s.Phone,
            Address = s.Address,
            Email = s.Email
        };

        public static InventoryTransactionDto ToInventoryTransactionDto(InventoryTransaction t) => new()
        {
            Id = t.Id,
            ProductId = t.ProductId,
            Product = t.Product != null ? ToProductDto(t.Product) : null,
            Type = t.Type,
            Quantity = t.Quantity,
            TransactionDate = t.TransactionDate,
            ReferenceId = t.ReferenceId,
            ReferenceType = t.ReferenceType,
            SupplierId = t.SupplierId,
            Supplier = t.Supplier != null ? ToSupplierDto(t.Supplier) : null,
            Note = t.Note,
            CreatedByName = t.CreatedByName,
            VoucherId = t.VoucherId,
            VoucherNumber = t.VoucherNumber,
            Unit = t.Unit,
            UnitPrice = t.UnitPrice,
            LineTotal = t.LineTotal,
            WarehouseName = t.WarehouseName,
            PartnerName = t.PartnerName,
            DelivererName = t.DelivererName,
            WarehouseKeeperName = t.WarehouseKeeperName,
            ReceiverName = t.ReceiverName,
            AccountantName = t.AccountantName,
            ManagerName = t.ManagerName
        };

        public static InventoryVoucherDto ToInventoryVoucherDto(InventoryVoucher v) => new()
        {
            Id = v.Id,
            VoucherNumber = v.VoucherNumber,
            Type = v.Type,
            VoucherDate = v.VoucherDate,
            WarehouseName = v.WarehouseName,
            SupplierId = v.SupplierId,
            Supplier = v.Supplier != null ? ToSupplierDto(v.Supplier) : null,
            CustomerId = v.CustomerId,
            Customer = v.Customer != null ? ToCustomerDto(v.Customer) : null,
            PartnerName = v.PartnerName,
            DelivererName = v.DelivererName,
            WarehouseKeeperName = v.WarehouseKeeperName,
            ReceiverName = v.ReceiverName,
            AccountantName = v.AccountantName,
            ManagerName = v.ManagerName,
            CreatedByName = v.CreatedByName,
            Note = v.Note,
            TotalQuantity = v.TotalQuantity,
            TotalAmount = v.TotalAmount,
            Items = v.Items.Select(ToInventoryTransactionDto).ToList()
        };

        public static OrderItemDto ToOrderItemDto(OrderItem oi) => new()
        {
            Id = oi.Id,
            OrderId = oi.OrderId,
            ProductId = oi.ProductId,
            Product = oi.Product != null ? ToProductDto(oi.Product) : null,
            Quantity = oi.Quantity,
            Price = oi.Price,
            CostPrice = oi.CostPrice
        };

        public static OrderDto ToOrderDto(Order o) => new()
        {
            Id = o.Id,
            CustomerId = o.CustomerId,
            Customer = o.Customer != null ? ToCustomerDto(o.Customer) : null,
            OrderDate = o.OrderDate,
            Status = o.Status,
            TotalAmount = o.TotalAmount,
            PaidAmount = o.PaidAmount,
            ShippingAddress = o.ShippingAddress,
            CreatedByName = o.CreatedByName,
            DeliveryProofImageUrl = o.DeliveryProofImageUrl,
            DeliveryLatitude = o.DeliveryLatitude,
            DeliveryLongitude = o.DeliveryLongitude,
            DeliveryAccuracyMeters = o.DeliveryAccuracyMeters,
            DeliveryAddressNote = o.DeliveryAddressNote,
            DeliveredAt = o.DeliveredAt,
            DeliveredByName = o.DeliveredByName,
            HoldExpiresAt = o.HoldExpiresAt,
            ReturnedAmount = o.Returns != null && o.Returns.Count > 0 ? o.Returns.Sum(r => r.TotalRefundAmount) : 0m,
            OrderItems = o.OrderItems.Select(ToOrderItemDto).ToList()
        };

        public static ProductBatchDto ToProductBatchDto(ProductBatch b) => new()
        {
            Id = b.Id,
            ProductId = b.ProductId,
            BatchNumber = b.BatchNumber,
            ManufacturingDate = b.ManufacturingDate,
            ExpiryDate = b.ExpiryDate,
            Quantity = b.Quantity,
            InitialQuantity = b.InitialQuantity,
            UnitCost = b.UnitCost,
            CreatedAt = b.CreatedAt
        };

        public static OrderReturnDto ToOrderReturnDto(OrderReturn r) => new()
        {
            Id = r.Id,
            ReturnCode = r.ReturnCode,
            OrderId = r.OrderId,
            Reason = r.Reason,
            TotalRefundAmount = r.TotalRefundAmount,
            RefundedCashAmount = r.RefundedCashAmount,
            ProcessedByUserId = r.ProcessedByUserId,
            ProcessedByUsername = r.ProcessedByUsername,
            CreatedAt = r.CreatedAt,
            Items = r.Items.Select(i => new OrderReturnItemDto
            {
                Id = i.Id,
                OrderReturnId = i.OrderReturnId,
                ProductId = i.ProductId,
                ProductName = i.Product?.Name ?? $"Sản phẩm #{i.ProductId}",
                ProductSku = i.Product?.Sku ?? string.Empty,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                LineTotal = i.UnitPrice * i.Quantity,
                RestockToInventory = i.RestockToInventory
            }).ToList()
        };

        public static OrderPaymentDto ToOrderPaymentDto(OrderPayment p) => new()
        {
            Id = p.Id,
            OrderId = p.OrderId,
            Amount = p.Amount,
            PaymentMethod = p.PaymentMethod,
            ReferenceCode = p.ReferenceCode,
            Note = p.Note,
            CollectedByUserId = p.CollectedByUserId,
            CollectedByUsername = p.CollectedByUsername,
            CreatedAt = p.CreatedAt
        };
    }
}
