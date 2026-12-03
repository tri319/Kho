using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class OrderPayment
    {
        public int Id { get; set; }

        public int OrderId { get; set; }
        public Order? Order { get; set; }

        public decimal Amount { get; set; }

        [Required]
        [MaxLength(32)]
        public string PaymentMethod { get; set; } = "Cash"; // Cash, BankTransfer, Card, Other

        [MaxLength(100)]
        public string? ReferenceCode { get; set; }

        [MaxLength(500)]
        public string? Note { get; set; }

        public int? CollectedByUserId { get; set; }

        [MaxLength(150)]
        public string CollectedByUsername { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
