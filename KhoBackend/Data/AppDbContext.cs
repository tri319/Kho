using Microsoft.EntityFrameworkCore;
using KhoBackend.Models;

namespace KhoBackend.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Product> Products { get; set; }
        public DbSet<Supplier> Suppliers { get; set; }
        public DbSet<InventoryTransaction> InventoryTransactions { get; set; }
        public DbSet<InventoryVoucher> InventoryVouchers { get; set; }
        
        public DbSet<Category> Categories { get; set; }
        public DbSet<Customer> Customers { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<AiApiConfig> AiApiConfigs { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Product>(e =>
            {
                e.Property(p => p.Price).HasColumnType("decimal(18,2)");
                e.Property(p => p.CostPrice).HasColumnType("decimal(18,2)");
                e.Property(p => p.RowVersion).IsRowVersion();
                e.ToTable(t => t.HasCheckConstraint("CK_Products_Stock_NonNegative", "[StockQuantity] >= 0"));
            });

            modelBuilder.Entity<Customer>(e =>
            {
                e.Property(c => c.TotalPurchased).HasColumnType("decimal(18,2)");
            });

            modelBuilder.Entity<Order>(e =>
            {
                e.Property(o => o.TotalAmount).HasColumnType("decimal(18,2)");
                e.Property(o => o.PaidAmount).HasColumnType("decimal(18,2)");
            });

            modelBuilder.Entity<OrderItem>(e =>
            {
                e.Property(oi => oi.Price).HasColumnType("decimal(18,2)");
                e.Property(oi => oi.CostPrice).HasColumnType("decimal(18,2)");
                e.ToTable(t => t.HasCheckConstraint("CK_OrderItems_Quantity_Positive", "[Quantity] > 0"));
            });

            modelBuilder.Entity<InventoryTransaction>(e =>
            {
                e.Property(t => t.UnitPrice).HasColumnType("decimal(18,2)");
                e.Property(t => t.LineTotal).HasColumnType("decimal(18,2)");
                e.ToTable(t => t.HasCheckConstraint("CK_InventoryTransactions_Quantity_Valid", "([Type] = N'ADJUST' AND [Quantity] <> 0) OR ([Type] <> N'ADJUST' AND [Quantity] > 0)"));
            });

            modelBuilder.Entity<InventoryVoucher>(e =>
            {
                e.Property(v => v.TotalAmount).HasColumnType("decimal(18,2)");
            });
        }
    }
}
