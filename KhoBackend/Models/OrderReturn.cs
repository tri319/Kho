using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace KhoBackend.Models
{
    public class OrderReturn
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(64)]
        public string ReturnCode { get; set; } = string.Empty;

        [Required]
        public int OrderId { get; set; }

        [ForeignKey(nameof(OrderId))]
        public Order? Order { get; set; }

        [Required]
        [MaxLength(500)]
        public string Reason { get; set; } = string.Empty;

        public decimal TotalRefundAmount { get; set; }

        public decimal RefundedCashAmount { get; set; }

        public int? ProcessedByUserId { get; set; }

        [Required]
        [MaxLength(150)]
        public string ProcessedByUsername { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public List<OrderReturnItem> Items { get; set; } = new();
    }
}
