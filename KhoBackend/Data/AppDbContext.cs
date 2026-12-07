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
        public DbSet<OrderPayment> OrderPayments { get; set; }
        public DbSet<OrderReturn> OrderReturns { get; set; }
        public DbSet<OrderReturnItem> OrderReturnItems { get; set; }
        public DbSet<ProductBatch> ProductBatches { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<IdempotencyRecord> IdempotencyRecords { get; set; }
        public DbSet<AiApiConfig> AiApiConfigs { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Product>(e =>
            {
                e.Property(p => p.Sku).HasMaxLength(100);
                e.Property(p => p.Name).HasMaxLength(300);
                e.Property(p => p.Price).HasColumnType("decimal(18,2)");
                e.Property(p => p.CostPrice).HasColumnType("decimal(18,2)");
                e.Property(p => p.RowVersion).IsRowVersion();
                e.ToTable(t => t.HasCheckConstraint("CK_Products_Stock_NonNegative", "[StockQuantity] >= 0"));
                e.HasIndex(p => p.Sku).HasDatabaseName("IX_Products_Sku");
                e.HasIndex(p => p.Name).HasDatabaseName("IX_Products_Name");
                e.HasIndex(p => p.CreatedAt).HasDatabaseName("IX_Products_CreatedAt");
                e.HasIndex(p => new { p.StockQuantity, p.MinStockLevel })
                    .HasDatabaseName("IX_Products_StockQuantity_MinStockLevel")
                    .IncludeProperties(p => new { p.Price, p.CostPrice, p.ExpiryDate });
                e.HasIndex(p => p.ExpiryDate)
                    .HasDatabaseName("IX_Products_ExpiryDate")
                    .IncludeProperties(p => new { p.StockQuantity, p.MinStockLevel });
                e.HasIndex(p => new { p.CategoryId, p.StockQuantity })
                    .HasDatabaseName("IX_Products_CategoryId_StockQuantity")
                    .IncludeProperties(p => p.CostPrice);
            });

            modelBuilder.Entity<Customer>(e =>
            {
                e.Property(c => c.TotalPurchased).HasColumnType("decimal(18,2)");
            });

            modelBuilder.Entity<Order>(e =>
            {
                e.Property(o => o.Status).HasMaxLength(32);
                e.Property(o => o.TotalAmount).HasColumnType("decimal(18,2)");
                e.Property(o => o.PaidAmount).HasColumnType("decimal(18,2)");
                e.HasIndex(o => new { o.OrderDate, o.Status })
                    .HasDatabaseName("IX_Orders_OrderDate_Status")
                    .IncludeProperties(o => new { o.TotalAmount, o.PaidAmount, o.CustomerId });
                e.HasIndex(o => new { o.Status, o.OrderDate })
                    .HasDatabaseName("IX_Orders_Status_OrderDate")
                    .IncludeProperties(o => new { o.TotalAmount, o.PaidAmount });
            });

            modelBuilder.Entity<OrderItem>(e =>
            {
                e.Property(oi => oi.Price).HasColumnType("decimal(18,2)");
                e.Property(oi => oi.CostPrice).HasColumnType("decimal(18,2)");
                e.ToTable(t => t.HasCheckConstraint("CK_OrderItems_Quantity_Positive", "[Quantity] > 0"));
            });

            modelBuilder.Entity<OrderPayment>(e =>
            {
                e.Property(p => p.Amount).HasColumnType("decimal(18,2)");
                e.Property(p => p.PaymentMethod).HasMaxLength(32);
                e.Property(p => p.ReferenceCode).HasMaxLength(100);
                e.Property(p => p.Note).HasMaxLength(500);
                e.Property(p => p.CollectedByUsername).HasMaxLength(150);
                e.ToTable(t => t.HasCheckConstraint("CK_OrderPayments_Amount_NonZero", "[Amount] <> 0"));
                e.HasIndex(p => new { p.OrderId, p.CreatedAt })
                    .HasDatabaseName("IX_OrderPayments_OrderId_CreatedAt");
            });

            modelBuilder.Entity<InventoryTransaction>(e =>
            {
                e.Property(t => t.Type).HasMaxLength(20);
                e.Property(t => t.ReferenceType).HasMaxLength(32);
                e.Property(t => t.UnitPrice).HasColumnType("decimal(18,2)");
                e.Property(t => t.LineTotal).HasColumnType("decimal(18,2)");
                e.ToTable(t => t.HasCheckConstraint("CK_InventoryTransactions_Quantity_Valid", "([Type] = N'ADJUST' AND [Quantity] <> 0) OR ([Type] <> N'ADJUST' AND [Quantity] > 0)"));
                e.HasIndex(t => new { t.TransactionDate, t.Type })
                    .HasDatabaseName("IX_InventoryTransactions_TransactionDate_Type");
            });

            modelBuilder.Entity<InventoryVoucher>(e =>
            {
                e.Property(v => v.Type).HasMaxLength(20);
                e.Property(v => v.TotalAmount).HasColumnType("decimal(18,2)");
                e.HasIndex(v => new { v.VoucherDate, v.Type })
                    .HasDatabaseName("IX_InventoryVouchers_VoucherDate_Type")
                    .IncludeProperties(v => new { v.TotalAmount, v.TotalQuantity, v.VoucherNumber });
            });

            modelBuilder.Entity<AuditLog>(e =>
            {
                e.HasIndex(l => l.CreatedAt)
                    .HasDatabaseName("IX_AuditLogs_CreatedAt")
                    .IncludeProperties(l => new { l.Action, l.ActorEmail });
            });

            modelBuilder.Entity<User>(e =>
            {
                e.Property(u => u.FailedLoginCount).HasDefaultValue(0);
                e.Property(u => u.TokenVersion).HasDefaultValue(1);
            });

            modelBuilder.Entity<RefreshToken>(e =>
            {
                e.Property(rt => rt.TokenHash).HasMaxLength(128);
                e.Property(rt => rt.FamilyId).HasMaxLength(64);
                e.Property(rt => rt.ReplacedByTokenHash).HasMaxLength(128);
                e.Property(rt => rt.DeviceInfo).HasMaxLength(256);
                e.Property(rt => rt.CreatedByIp).HasMaxLength(64);
                e.Property(rt => rt.RevokeReason).HasMaxLength(128);
                e.HasIndex(rt => rt.TokenHash)
                    .IsUnique()
                    .HasDatabaseName("IX_RefreshTokens_TokenHash");
                e.HasIndex(rt => rt.FamilyId)
                    .HasDatabaseName("IX_RefreshTokens_FamilyId");
                e.HasIndex(rt => new { rt.UserId, rt.RevokedAtUtc, rt.ExpiresAtUtc })
                    .HasDatabaseName("IX_RefreshTokens_UserId_Active");
                e.HasOne(rt => rt.User)
                    .WithMany()
                    .HasForeignKey(rt => rt.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<IdempotencyRecord>(e =>
            {
                e.Property(ir => ir.IdempotencyKey).HasMaxLength(100);
                e.Property(ir => ir.RequestMethod).HasMaxLength(16);
                e.Property(ir => ir.RequestPath).HasMaxLength(256);
                e.Property(ir => ir.RequestPayloadHash).HasMaxLength(128);
                e.HasIndex(ir => new { ir.UserId, ir.IdempotencyKey, ir.RequestPath })
                    .IsUnique()
                    .HasDatabaseName("IX_IdempotencyRecords_UserId_Key_Path");
            });

            modelBuilder.Entity<OrderReturn>(e =>
            {
                e.Property(r => r.ReturnCode).HasMaxLength(64);
                e.Property(r => r.Reason).HasMaxLength(500);
                e.Property(r => r.TotalRefundAmount).HasColumnType("decimal(18,2)");
                e.Property(r => r.RefundedCashAmount).HasColumnType("decimal(18,2)");
                e.Property(r => r.ProcessedByUsername).HasMaxLength(150);
                e.HasIndex(r => r.ReturnCode)
                    .IsUnique()
                    .HasDatabaseName("IX_OrderReturns_ReturnCode");
                e.HasIndex(r => new { r.OrderId, r.CreatedAt })
                    .HasDatabaseName("IX_OrderReturns_OrderId_CreatedAt");
                e.HasOne(r => r.Order)
                    .WithMany(o => o.Returns)
                    .HasForeignKey(r => r.OrderId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<OrderReturnItem>(e =>
            {
                e.Property(i => i.UnitPrice).HasColumnType("decimal(18,2)");
                e.ToTable(t => t.HasCheckConstraint("CK_OrderReturnItems_Quantity_Positive", "[Quantity] > 0"));
                e.HasOne(i => i.OrderReturn)
                    .WithMany(r => r.Items)
                    .HasForeignKey(i => i.OrderReturnId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(i => i.Product)
                    .WithMany()
                    .HasForeignKey(i => i.ProductId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ProductBatch>(e =>
            {
                e.Property(b => b.BatchNumber).HasMaxLength(64);
                e.Property(b => b.UnitCost).HasColumnType("decimal(18,2)");
                e.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_ProductBatches_Quantity_NonNegative", "[Quantity] >= 0");
                    t.HasCheckConstraint("CK_ProductBatches_InitialQuantity_NonNegative", "[InitialQuantity] >= 0");
                });
                e.HasIndex(b => new { b.ProductId, b.ExpiryDate, b.Id })
                    .HasDatabaseName("IX_ProductBatches_ProductId_ExpiryDate_Id");
                e.HasOne(b => b.Product)
                    .WithMany()
                    .HasForeignKey(b => b.ProductId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
