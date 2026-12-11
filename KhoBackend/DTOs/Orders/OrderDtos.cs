using KhoBackend.DTOs.Catalog;
using KhoBackend.DTOs.Partners;

namespace KhoBackend.DTOs.Orders
{
    public class OrderItemDto
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public int ProductId { get; set; }
        public ProductDto? Product { get; set; }
        public int Quantity { get; set; }
        public decimal Price { get; set; }
        public decimal CostPrice { get; set; }
    }

    public class OrderDto
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public CustomerDto? Customer { get; set; }
        public DateTime OrderDate { get; set; }
        public string Status { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public string? ShippingAddress { get; set; }
        public string? CreatedByName { get; set; }
        public string? DeliveryProofImageUrl { get; set; }
        public double? DeliveryLatitude { get; set; }
        public double? DeliveryLongitude { get; set; }
        public double? DeliveryAccuracyMeters { get; set; }
        public string? DeliveryAddressNote { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public string? DeliveredByName { get; set; }
        public DateTime? HoldExpiresAt { get; set; }
        public decimal ReturnedAmount { get; set; }
        public List<OrderItemDto> OrderItems { get; set; } = new();
    }

    public class OrderPaymentDto
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; } = "Cash";
        public string? ReferenceCode { get; set; }
        public string? Note { get; set; }
        public int? CollectedByUserId { get; set; }
        public string CollectedByUsername { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class CreateOrderPaymentDto
    {
        public decimal Amount { get; set; }
        public string? PaymentMethod { get; set; } = "Cash";
        public string? ReferenceCode { get; set; }
        public string? Note { get; set; }
    }

    public class CreateOrderItemDto
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
        public decimal Price { get; set; }
    }

    public class CreateOrderDto
    {
        public int CustomerId { get; set; }
        public string? Status { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal? InitialPaidAmount { get; set; }
        public string? PaymentMethod { get; set; }
        public string? PaymentReferenceCode { get; set; }
        public string? ShippingAddress { get; set; }
        public string? CreatedByName { get; set; }
        public DateTime? HoldExpiresAtUtc { get; set; }
        public List<CreateOrderItemDto> OrderItems { get; set; } = new();
    }

    public class UpdateOrderPaymentDto
    {
        public decimal? PaidAmount { get; set; }
        public string? Status { get; set; }
        public string? DeliveryProofImageUrl { get; set; }
        public double? DeliveryLatitude { get; set; }
        public double? DeliveryLongitude { get; set; }
        public double? DeliveryAccuracyMeters { get; set; }
        public string? DeliveryAddressNote { get; set; }
    }

    public class OrderPagedQueryDto : KhoBackend.DTOs.Common.PaginationQueryDto
    {
        public string? Status { get; set; }
        public int? CustomerId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
    }

    public class CreateOrderReturnItemDto
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
        public bool RestockToInventory { get; set; } = true;
    }

    public class CreateOrderReturnDto
    {
        public string Reason { get; set; } = string.Empty;
        public List<CreateOrderReturnItemDto> Items { get; set; } = new();
    }

    public class OrderReturnItemDto
    {
        public int Id { get; set; }
        public int OrderReturnId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string ProductSku { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineTotal { get; set; }
        public bool RestockToInventory { get; set; }
    }

    public class OrderReturnDto
    {
        public int Id { get; set; }
        public string ReturnCode { get; set; } = string.Empty;
        public int OrderId { get; set; }
        public string Reason { get; set; } = string.Empty;
        public decimal TotalRefundAmount { get; set; }
        public decimal RefundedCashAmount { get; set; }
        public int? ProcessedByUserId { get; set; }
        public string ProcessedByUsername { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public List<OrderReturnItemDto> Items { get; set; } = new();
    }
}
