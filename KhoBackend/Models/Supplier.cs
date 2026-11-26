namespace KhoBackend.Models
{
    public class Supplier
    {
        public int Id { get; set; }
        public required string Name { get; set; }
        public required string Phone { get; set; }
        public string? Address { get; set; }
        public string? Email { get; set; }
    }
}
