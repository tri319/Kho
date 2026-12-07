using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace KhoBackend.Models
{
    public class OrderReturnItem
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int OrderReturnId { get; set; }

        [ForeignKey(nameof(OrderReturnId))]
        public OrderReturn? OrderReturn { get; set; }

        [Required]
        public int ProductId { get; set; }

        [ForeignKey(nameof(ProductId))]
        public Product? Product { get; set; }

        public int Quantity { get; set; }

        public decimal UnitPrice { get; set; }

        public bool RestockToInventory { get; set; } = true;
    }
}
