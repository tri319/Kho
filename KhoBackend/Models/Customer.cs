namespace KhoBackend.Models
{
    public class Customer
    {
        public int Id { get; set; }
        public required string Name { get; set; }
        public required string Phone { get; set; }
        public string? Address { get; set; }
        public string? Email { get; set; }
        public decimal TotalPurchased { get; set; } = 0m;
    }
}
