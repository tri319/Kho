using KhoBackend.Helpers;
using KhoBackend.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;

namespace KhoBackend.Data
{
    public static class DbInitializer
    {
        public static void Initialize(AppDbContext context, bool forceRecreate = false)
        {
            EnsureAdvancedColumns(context);

            if (forceRecreate)
            {
                ResetAndSeedAll(context);
                BackfillFinancialAndAuditData(context);
                return;
            }

            // 1. TÀI KHOẢN NGƯỜI DÙNG & PHÂN QUYỀN
            SeedUsers(context);

            // 2. DANH MỤC SẢN PHẨM (Categories)
            SeedCategories(context);

            // 3. NHÀ CUNG CẤP (Suppliers)
            SeedSuppliers(context);

            // 4. KHÁCH HÀNG (Customers)
            SeedCustomers(context);

            // 5. SẢN PHẨM (Products)
            SeedProducts(context);

            // 6. ĐƠN HÀNG & LỊCH SỬ KHO (Orders & Transactions)
            SeedOrdersAndTransactions(context);

            // 7. ĐỒNG BỘ DỮ LIỆU TÀI CHÍNH, GIÁ VỐN, CÔNG NỢ & NHÂN VIÊN LẬP PHIẾU
            BackfillFinancialAndAuditData(context);

            // 8. CẤU HÌNH API TRỢ LÝ AI GEMINI MẶC ĐỊNH
            SeedAiApiConfig(context);
        }

        private static void EnsureAdvancedColumns(AppDbContext context)
        {
            var sql = @"
                IF COL_LENGTH('Products', 'CostPrice') IS NULL
                    ALTER TABLE Products ADD CostPrice float NOT NULL DEFAULT 0;

                IF COL_LENGTH('Orders', 'PaidAmount') IS NULL
                    ALTER TABLE Orders ADD PaidAmount float NOT NULL DEFAULT 0;

                IF COL_LENGTH('Orders', 'CreatedByName') IS NULL
                    ALTER TABLE Orders ADD CreatedByName nvarchar(max) NULL;

                IF COL_LENGTH('Orders', 'DeliveryProofImageUrl') IS NULL
                    ALTER TABLE Orders ADD DeliveryProofImageUrl nvarchar(max) NULL;

                IF COL_LENGTH('Orders', 'DeliveryLatitude') IS NULL
                    ALTER TABLE Orders ADD DeliveryLatitude float NULL;

                IF COL_LENGTH('Orders', 'DeliveryLongitude') IS NULL
                    ALTER TABLE Orders ADD DeliveryLongitude float NULL;

                IF COL_LENGTH('Orders', 'DeliveryAccuracyMeters') IS NULL
                    ALTER TABLE Orders ADD DeliveryAccuracyMeters float NULL;

                IF COL_LENGTH('Orders', 'DeliveryAddressNote') IS NULL
                    ALTER TABLE Orders ADD DeliveryAddressNote nvarchar(max) NULL;

                IF COL_LENGTH('Orders', 'DeliveredAt') IS NULL
                    ALTER TABLE Orders ADD DeliveredAt datetime2 NULL;

                IF COL_LENGTH('Orders', 'DeliveredByName') IS NULL
                    ALTER TABLE Orders ADD DeliveredByName nvarchar(max) NULL;

                IF COL_LENGTH('OrderItems', 'CostPrice') IS NULL
                    ALTER TABLE OrderItems ADD CostPrice float NOT NULL DEFAULT 0;

                IF COL_LENGTH('InventoryTransactions', 'CreatedByName') IS NULL
                    ALTER TABLE InventoryTransactions ADD CreatedByName nvarchar(max) NULL;

                IF OBJECT_ID('InventoryVouchers', 'U') IS NULL
                BEGIN
                    CREATE TABLE InventoryVouchers (
                        Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
                        VoucherNumber nvarchar(50) NOT NULL DEFAULT '',
                        Type nvarchar(max) NOT NULL,
                        VoucherDate datetime2 NOT NULL DEFAULT GETUTCDATE(),
                        WarehouseName nvarchar(max) NULL,
                        SupplierId int NULL,
                        CustomerId int NULL,
                        PartnerName nvarchar(max) NULL,
                        DelivererName nvarchar(max) NULL,
                        WarehouseKeeperName nvarchar(max) NULL,
                        ReceiverName nvarchar(max) NULL,
                        AccountantName nvarchar(max) NULL,
                        ManagerName nvarchar(max) NULL,
                        CreatedByName nvarchar(max) NULL,
                        Note nvarchar(max) NULL,
                        TotalQuantity int NOT NULL DEFAULT 0,
                        TotalAmount float NOT NULL DEFAULT 0,
                        CONSTRAINT FK_InventoryVouchers_Suppliers_SupplierId FOREIGN KEY (SupplierId) REFERENCES Suppliers(Id),
                        CONSTRAINT FK_InventoryVouchers_Customers_CustomerId FOREIGN KEY (CustomerId) REFERENCES Customers(Id)
                    );
                END

                IF COL_LENGTH('InventoryTransactions', 'VoucherId') IS NULL
                    ALTER TABLE InventoryTransactions ADD VoucherId int NULL;

                IF COL_LENGTH('InventoryTransactions', 'VoucherNumber') IS NULL
                    ALTER TABLE InventoryTransactions ADD VoucherNumber nvarchar(max) NULL;

                IF COL_LENGTH('InventoryTransactions', 'Unit') IS NULL
                    ALTER TABLE InventoryTransactions ADD Unit nvarchar(max) NULL;

                IF COL_LENGTH('InventoryTransactions', 'UnitPrice') IS NULL
                    ALTER TABLE InventoryTransactions ADD UnitPrice float NOT NULL DEFAULT 0;

                IF COL_LENGTH('InventoryTransactions', 'LineTotal') IS NULL
                    ALTER TABLE InventoryTransactions ADD LineTotal float NOT NULL DEFAULT 0;

                IF COL_LENGTH('InventoryTransactions', 'WarehouseName') IS NULL
                    ALTER TABLE InventoryTransactions ADD WarehouseName nvarchar(max) NULL;

                IF COL_LENGTH('InventoryTransactions', 'PartnerName') IS NULL
                    ALTER TABLE InventoryTransactions ADD PartnerName nvarchar(max) NULL;

                IF COL_LENGTH('InventoryTransactions', 'DelivererName') IS NULL
                    ALTER TABLE InventoryTransactions ADD DelivererName nvarchar(max) NULL;

                IF COL_LENGTH('InventoryTransactions', 'WarehouseKeeperName') IS NULL
                    ALTER TABLE InventoryTransactions ADD WarehouseKeeperName nvarchar(max) NULL;

                IF COL_LENGTH('InventoryTransactions', 'ReceiverName') IS NULL
                    ALTER TABLE InventoryTransactions ADD ReceiverName nvarchar(max) NULL;

                IF COL_LENGTH('InventoryTransactions', 'AccountantName') IS NULL
                    ALTER TABLE InventoryTransactions ADD AccountantName nvarchar(max) NULL;

                IF COL_LENGTH('InventoryTransactions', 'ManagerName') IS NULL
                    ALTER TABLE InventoryTransactions ADD ManagerName nvarchar(max) NULL;

                IF OBJECT_ID('FK_InventoryTransactions_InventoryVouchers_VoucherId', 'F') IS NULL
                BEGIN
                    ALTER TABLE InventoryTransactions
                    ADD CONSTRAINT FK_InventoryTransactions_InventoryVouchers_VoucherId
                    FOREIGN KEY (VoucherId) REFERENCES InventoryVouchers(Id);
                END

                IF OBJECT_ID('AiApiConfigs', 'U') IS NULL
                BEGIN
                    CREATE TABLE AiApiConfigs (
                        Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
                        ProviderName nvarchar(50) NOT NULL DEFAULT 'Gemini',
                        ApiKey nvarchar(max) NOT NULL DEFAULT '',
                        ModelName nvarchar(100) NOT NULL DEFAULT 'gemini-3.5-flash',
                        IsEnabled bit NOT NULL DEFAULT 1,
                        SystemPrompt nvarchar(max) NULL,
                        UpdatedAt datetime2 NOT NULL DEFAULT GETUTCDATE(),
                        UpdatedBy nvarchar(150) NULL
                    );
                END

                IF OBJECT_ID('AuditLogs', 'U') IS NULL
                BEGIN
                    CREATE TABLE AuditLogs (
                        Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
                        ActorEmail nvarchar(150) NOT NULL DEFAULT '',
                        ActorName nvarchar(150) NOT NULL DEFAULT '',
                        Action nvarchar(80) NOT NULL DEFAULT '',
                        EntityType nvarchar(80) NOT NULL DEFAULT '',
                        EntityId int NULL,
                        Details nvarchar(max) NOT NULL DEFAULT '',
                        CreatedAt datetime2 NOT NULL DEFAULT GETUTCDATE()
                    );
                END
            ";
            try
            {
                context.Database.ExecuteSqlRaw(sql);
            }
            catch { }
        }

        private static void SeedAiApiConfig(AppDbContext context)
        {
            try
            {
                var envKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
                if (!context.AiApiConfigs.Any() && !string.IsNullOrWhiteSpace(envKey))
                {
                    context.AiApiConfigs.Add(new AiApiConfig
                    {
                        ProviderName = "Gemini",
                        ApiKey = envKey,
                        ModelName = "gemini-3.5-flash",
                        IsEnabled = true,
                        SystemPrompt = "Bạn là Trợ lý AI KhoXR chuyên nghiệp. Hãy trả lời ngắn gọn, chính xác bằng tiếng Việt dựa trên dữ liệu thực tế của kho hàng, đơn hàng, công nợ, khách hàng và nhà cung cấp được cung cấp.",
                        UpdatedAt = DateTime.UtcNow,
                        UpdatedBy = "System Seed"
                    });
                    context.SaveChanges();
                }
            }
            catch { }
        }

        private static void BackfillFinancialAndAuditData(AppDbContext context)
        {
            bool changed = false;

            // 1. Cập nhật Giá vốn (CostPrice) cho sản phẩm nếu chưa có (~75% - 80% giá bán)
            var products = context.Products.ToList();
            foreach (var p in products)
            {
                if (p.CostPrice <= 0 && p.Price > 0)
                {
                    p.CostPrice = Math.Round((p.Price * 0.76) / 1000.0) * 1000.0;
                    if (p.CostPrice <= 0) p.CostPrice = Math.Round(p.Price * 0.76);
                    changed = true;
                }
            }
            if (changed) context.SaveChanges();

            var prodCostMap = products.ToDictionary(p => p.Id, p => p.CostPrice);

            // 2. Cập nhật CostPrice cho OrderItems nếu chưa có
            var orderItems = context.OrderItems.Where(oi => oi.CostPrice <= 0).ToList();
            foreach (var oi in orderItems)
            {
                if (prodCostMap.TryGetValue(oi.ProductId, out var cost) && cost > 0)
                {
                    oi.CostPrice = cost;
                    changed = true;
                }
            }

            // 3. Cập nhật PaidAmount & CreatedByName cho Orders nếu chưa có
            var orders = context.Orders.OrderBy(o => o.Id).ToList();
            var salesStaffList = new[]
            {
                "Lê Thị Lan (Kinh doanh)",
                "Trần Ngọc Trí (Admin)",
                "Trần Minh Quân (Kinh doanh 2)",
                "Quản trị viên hệ thống"
            };

            for (int i = 0; i < orders.Count; i++)
            {
                var o = orders[i];
                if (string.IsNullOrEmpty(o.CreatedByName))
                {
                    o.CreatedByName = salesStaffList[i % salesStaffList.Length];
                    changed = true;
                }

                if (o.PaidAmount <= 0 && o.Status != "CANCELLED")
                {
                    if (o.Status == "PENDING")
                    {
                        o.PaidAmount = Math.Round((o.TotalAmount * 0.3) / 1000.0) * 1000.0;
                    }
                    else if (i % 5 == 1 || i % 7 == 2)
                    {
                        // Một số đơn đại lý/công trình thanh toán trước 60% (còn công nợ)
                        o.PaidAmount = Math.Round((o.TotalAmount * 0.6) / 1000.0) * 1000.0;
                    }
                    else
                    {
                        o.PaidAmount = o.TotalAmount;
                    }
                    changed = true;
                }
            }

            // 4. Cập nhật CreatedByName, Unit, UnitPrice, LineTotal & gán Voucher cho InventoryTransactions cũ
            var prodMap = products.ToDictionary(p => p.Id);
            var supplierMap = context.Suppliers.ToDictionary(s => s.Id, s => s.Name);
            var allTxs = context.InventoryTransactions.OrderBy(t => t.Id).ToList();
            foreach (var tx in allTxs)
            {
                if (string.IsNullOrEmpty(tx.CreatedByName))
                {
                    tx.CreatedByName = tx.Type == "OUT"
                        ? "Lê Thị Lan (Kinh doanh)"
                        : "Nguyễn Văn Kho (Thủ kho)";
                    changed = true;
                }
                if (string.IsNullOrEmpty(tx.Unit))
                {
                    tx.Unit = "Cái";
                    changed = true;
                }
                if (string.IsNullOrEmpty(tx.WarehouseName))
                {
                    tx.WarehouseName = "Kho chính";
                    changed = true;
                }
                if (tx.UnitPrice <= 0 && prodMap.TryGetValue(tx.ProductId, out var prod))
                {
                    tx.UnitPrice = tx.Type == "IN"
                        ? (prod.CostPrice > 0 ? prod.CostPrice : prod.Price)
                        : prod.Price;
                    tx.LineTotal = Math.Abs(tx.Quantity) * tx.UnitPrice;
                    changed = true;
                }
                if (string.IsNullOrEmpty(tx.PartnerName) && tx.SupplierId.HasValue && supplierMap.TryGetValue(tx.SupplierId.Value, out var sName))
                {
                    tx.PartnerName = sName;
                    changed = true;
                }
            }
            if (changed) context.SaveChanges();

            // Tự động tạo InventoryVoucher cho các InventoryTransaction chưa có VoucherId (để in/xem đồng bộ)
            var unlinkedTxs = context.InventoryTransactions
                .Where(t => t.VoucherId == null)
                .OrderBy(t => t.TransactionDate)
                .ThenBy(t => t.Id)
                .ToList();

            if (unlinkedTxs.Any())
            {
                // Gom nhóm các giao dịch xuất kho cùng 1 Order (ReferenceId != null) vào 1 phiếu xuất
                var orderGroups = unlinkedTxs
                    .Where(t => t.ReferenceId != null)
                    .GroupBy(t => new { t.ReferenceId, t.Type });

                foreach (var grp in orderGroups)
                {
                    var first = grp.First();
                    var ord = orders.FirstOrDefault(o => o.Id == grp.Key.ReferenceId);
                    var cust = ord != null ? context.Customers.FirstOrDefault(c => c.Id == ord.CustomerId) : null;
                    var voucher = new InventoryVoucher
                    {
                        Type = grp.Key.Type,
                        VoucherDate = first.TransactionDate,
                        WarehouseName = first.WarehouseName ?? "Kho chính",
                        CustomerId = cust?.Id,
                        PartnerName = cust?.Name ?? first.PartnerName,
                        DelivererName = first.CreatedByName ?? "Nhân viên kho",
                        WarehouseKeeperName = "Nguyễn Văn Kho",
                        ReceiverName = cust?.Name ?? first.ReceiverName,
                        AccountantName = "Trần Kế Toán",
                        ManagerName = "Trần Ngọc Trí",
                        CreatedByName = first.CreatedByName ?? "Hệ thống",
                        Note = first.Note,
                        TotalQuantity = grp.Sum(x => x.Quantity),
                        TotalAmount = grp.Sum(x => x.LineTotal)
                    };
                    context.InventoryVouchers.Add(voucher);
                    context.SaveChanges();
                    voucher.VoucherNumber = voucher.Id.ToString("D7");
                    foreach (var tx in grp)
                    {
                        tx.VoucherId = voucher.Id;
                        tx.VoucherNumber = voucher.VoucherNumber;
                        tx.PartnerName ??= voucher.PartnerName;
                    }
                    context.SaveChanges();
                }

                // Các giao dịch lẻ không có ReferenceId
                foreach (var tx in unlinkedTxs.Where(t => t.ReferenceId == null))
                {
                    var voucher = new InventoryVoucher
                    {
                        Type = tx.Type,
                        VoucherDate = tx.TransactionDate,
                        WarehouseName = tx.WarehouseName ?? "Kho chính",
                        SupplierId = tx.SupplierId,
                        PartnerName = tx.PartnerName,
                        DelivererName = tx.Type == "IN" ? (tx.PartnerName ?? "Nhà cung cấp") : (tx.CreatedByName ?? "Thủ kho"),
                        WarehouseKeeperName = "Nguyễn Văn Kho",
                        ReceiverName = tx.Type == "IN" ? (tx.CreatedByName ?? "Thủ kho") : (tx.PartnerName ?? "Người nhận"),
                        AccountantName = "Trần Kế Toán",
                        ManagerName = "Trần Ngọc Trí",
                        CreatedByName = tx.CreatedByName ?? "Hệ thống",
                        Note = tx.Note,
                        TotalQuantity = tx.Quantity,
                        TotalAmount = tx.LineTotal
                    };
                    context.InventoryVouchers.Add(voucher);
                    context.SaveChanges();
                    voucher.VoucherNumber = voucher.Id.ToString("D7");
                    tx.VoucherId = voucher.Id;
                    tx.VoucherNumber = voucher.VoucherNumber;
                    context.SaveChanges();
                }
            }

            // 5. Đồng bộ TotalPurchased cho khách hàng
            var customers = context.Customers.ToList();
            foreach (var cust in customers)
            {
                var successfulOrders = orders
                    .Where(o => o.CustomerId == cust.Id && (o.Status == "COMPLETED" || o.Status == "SHIPPED"));
                cust.TotalPurchased = successfulOrders.Sum(o => o.TotalAmount);
            }

            context.SaveChanges();
        }

        public static void ResetAndSeedAll(AppDbContext context)
        {
            // Xóa dữ liệu theo thứ tự khóa ngoại để tránh xung đột
            context.InventoryTransactions.RemoveRange(context.InventoryTransactions);
            context.InventoryVouchers.RemoveRange(context.InventoryVouchers);
            context.OrderItems.RemoveRange(context.OrderItems);
            context.Orders.RemoveRange(context.Orders);
            context.Products.RemoveRange(context.Products);
            context.Customers.RemoveRange(context.Customers);
            context.Suppliers.RemoveRange(context.Suppliers);
            context.Categories.RemoveRange(context.Categories);
            context.SaveChanges();

            SeedUsers(context);
            SeedCategories(context);
            SeedSuppliers(context);
            SeedCustomers(context);
            SeedProducts(context);
            SeedOrdersAndTransactions(context);
        }

        private static void SeedUsers(AppDbContext context)
        {
            // 1. SuperAdmin 1 (Google Login)
            var superAdmin = context.Users.FirstOrDefault(u => u.Email.ToLower() == "trin99832@gmail.com");
            if (superAdmin == null)
            {
                superAdmin = new User
                {
                    Email = "trin99832@gmail.com",
                    Name = "Trần Ngọc Trí",
                    Role = "Admin",
                    CreatedAt = DateTime.UtcNow.AddDays(-60)
                };
                context.Users.Add(superAdmin);
            }
            else
            {
                superAdmin.Role = "Admin";
            }

            // 2. SuperAdmin 2 (Google Login)
            var empTri = context.Users.FirstOrDefault(u => u.Email.ToLower() == "nttri9999@gmail.com");
            if (empTri == null)
            {
                empTri = new User
                {
                    Email = "nttri9999@gmail.com",
                    Name = "Tri Trọng",
                    Role = "Employee",
                    CreatedAt = DateTime.UtcNow.AddDays(-60)
                };
                context.Users.Add(empTri);
            }

            // 3. Admin Mẫu (Mật khẩu: admin123)
            var sampleAdmin = context.Users.FirstOrDefault(u => u.Email.ToLower() == "admin@kho.com");
            if (sampleAdmin == null)
            {
                sampleAdmin = new User
                {
                    Email = "admin@kho.com",
                    Name = "Quản trị viên hệ thống",
                    Role = "Admin",
                    PasswordHash = PasswordHelper.HashPassword("admin123"),
                    CreatedAt = DateTime.UtcNow.AddDays(-60)
                };
                context.Users.Add(sampleAdmin);
            }

            // 4. Thủ kho trưởng (Mật khẩu: kho123)
            var sampleWarehouse = context.Users.FirstOrDefault(u => u.Email.ToLower() == "thukho@kho.com");
            if (sampleWarehouse == null)
            {
                sampleWarehouse = new User
                {
                    Email = "thukho@kho.com",
                    Name = "Nguyễn Văn Kho (Thủ kho)",
                    Role = "Employee",
                    PasswordHash = PasswordHelper.HashPassword("kho123"),
                    CreatedAt = DateTime.UtcNow.AddDays(-60)
                };
                context.Users.Add(sampleWarehouse);
            }

            // 5. Nhân viên kinh doanh 1 (Mật khẩu: nv123)
            var sampleSales1 = context.Users.FirstOrDefault(u => u.Email.ToLower() == "kinhdoanh@kho.com");
            if (sampleSales1 == null)
            {
                sampleSales1 = new User
                {
                    Email = "kinhdoanh@kho.com",
                    Name = "Lê Thị Lan (Kinh doanh)",
                    Role = "Employee",
                    PasswordHash = PasswordHelper.HashPassword("nv123"),
                    CreatedAt = DateTime.UtcNow.AddDays(-60)
                };
                context.Users.Add(sampleSales1);
            }

            // 6. Nhân viên kinh doanh 2 (Mật khẩu: nv123)
            var sampleSales2 = context.Users.FirstOrDefault(u => u.Email.ToLower() == "kinhdoanh2@kho.com");
            if (sampleSales2 == null)
            {
                sampleSales2 = new User
                {
                    Email = "kinhdoanh2@kho.com",
                    Name = "Trần Minh Quân (Kinh doanh 2)",
                    Role = "Employee",
                    PasswordHash = PasswordHelper.HashPassword("nv123"),
                    CreatedAt = DateTime.UtcNow.AddDays(-45)
                };
                context.Users.Add(sampleSales2);
            }

            // 7. Kế toán kho (Mật khẩu: kt123)
            var sampleAccountant = context.Users.FirstOrDefault(u => u.Email.ToLower() == "ketoan@kho.com");
            if (sampleAccountant == null)
            {
                sampleAccountant = new User
                {
                    Email = "ketoan@kho.com",
                    Name = "Phạm Thu Thảo (Kế toán kho)",
                    Role = "Employee",
                    PasswordHash = PasswordHelper.HashPassword("kt123"),
                    CreatedAt = DateTime.UtcNow.AddDays(-45)
                };
                context.Users.Add(sampleAccountant);
            }

            context.SaveChanges();
        }

        private static void SeedCategories(AppDbContext context)
        {
            if (context.Categories.Any()) return;

            var categories = new List<Category>
            {
                new Category { Name = "Thiết bị Điện tử & Công nghệ", Description = "Điện thoại thông minh, máy tính bảng, màn hình đồ họa, laptop và phụ kiện PC chính hãng" },
                new Category { Name = "Thiết bị Âm thanh & Phụ kiện", Description = "Loa di động bluetooth, tai nghe chống ồn, microphone chuyên dụng, loa thanh soundbar" },
                new Category { Name = "Điện gia dụng & Đời sống", Description = "Robot hút bụi lau nhà, máy lọc không khí bù ẩm, quạt thông minh, máy hút ẩm gia đình" },
                new Category { Name = "Thiết bị Nhà bếp & Tiện ích", Description = "Nồi chiên không dầu, bếp từ đôi, lò vi sóng đối lưu, máy xay sinh tố, nồi cơm cao tần" },
                new Category { Name = "Vật liệu Xây dựng & Sơn phủ", Description = "Xi măng cao cấp, sơn nước lau chùi ngoại thất, keo dán gạch, phụ gia chống thấm" },
                new Category { Name = "Dụng cụ Cầm tay & Kim khí", Description = "Máy khoan pin động lực, máy mài góc, bộ cờ lê, bulong ốc vít kỹ thuật chuyên nghiệp" },
                new Category { Name = "Thiết bị Chiếu sáng & Điện nước", Description = "Đèn LED siêu sáng, aptomat chống giật, cuộn dây cáp điện Cadivi, phụ kiện ống nước" },
                new Category { Name = "Thiết bị Mạng & Viễn thông", Description = "Router Wi-Fi 6, switch mạng gigabit PoE, dây cáp mạng chuẩn Cat6, tủ rack viễn thông" },
                new Category { Name = "Thiết bị An ninh & Giám sát", Description = "Camera an ninh Full HD/4K, đầu ghi NVR, khóa cửa thông minh vân tay, chuông cửa có hình" },
                new Category { Name = "Nội thất & Lưu trữ Kho bãi", Description = "Ghế công thái học Ergonomic, bàn làm việc nâng hạ điện, kệ sắt V lỗ đa năng chịu tải lớn" },
                new Category { Name = "Thực phẩm Chế biến & Đồ uống", Description = "Cà phê hạt đặc sản rang mộc, trà Ô Long hảo hạng, sữa hạt dinh dưỡng, yến sào cao cấp" },
                new Category { Name = "Văn phòng phẩm & Tiêu hao", Description = "Giấy in A4 cao cấp, bìa còng, mực in laser chính hãng, máy tính khoa học, sổ tay da" }
            };

            context.Categories.AddRange(categories);
            context.SaveChanges();
        }

        private static void SeedSuppliers(AppDbContext context)
        {
            if (context.Suppliers.Any()) return;

            var suppliers = new List<Supplier>
            {
                new Supplier { Name = "Công ty TNHH Phân Phối Công Nghệ DigiPro", Phone = "0903111222", Email = "contact@digipro.vn", Address = "123 Nguyễn Văn Cừ, Phường 2, Quận 5, TP.HCM" },
                new Supplier { Name = "Công ty TNHH Thiết Bị Âm Thanh Toàn Cầu SoundMax", Phone = "0918333444", Email = "sales@soundmax.vn", Address = "45 Lạc Long Quân, Nghĩa Đô, Cầu Giấy, Hà Nội" },
                new Supplier { Name = "Tập Đoàn Gia Dụng Thông Minh Sunhouse & Philips", Phone = "0977555666", Email = "cskh@smarthomecorp.vn", Address = "KCN VSIP 1, Thuận An, Bình Dương" },
                new Supplier { Name = "Tổng Kho Gia Dụng & Thiết Bị Nhà Bếp Elmich VN", Phone = "0968112233", Email = "elmich.distributor@elmich.vn", Address = "28 Điện Biên Phủ, Thanh Khê, Đà Nẵng" },
                new Supplier { Name = "Tổng Kho Vật Liệu Xây Dựng & Sơn An Khang", Phone = "0932777888", Email = "vatlieu.ankhang@gmail.com", Address = "88 Nguyễn Tri Phương, Thanh Khê, Đà Nẵng" },
                new Supplier { Name = "Xưởng Dụng Cụ Cầm Tay & Cơ Khí Phương Nam", Phone = "0988666777", Email = "phuongnam.tools@gmail.com", Address = "210 Quốc Lộ 1A, Bình Chánh, TP.HCM" },
                new Supplier { Name = "Công Ty Cổ Phần Thiết Bị Điện & Chiếu Sáng Đại Phát", Phone = "0944111333", Email = "daiphat.electric@gmail.com", Address = "56 Hoàng Diệu, Hồng Bàng, Hải Phòng" },
                new Supplier { Name = "Công Ty TNHH Viễn Thông & Giải Pháp Mạng Tân Tiến", Phone = "0904556677", Email = "tantien.network@gmail.com", Address = "78 Duy Tân, Dịch Vọng Hậu, Cầu Giấy, Hà Nội" },
                new Supplier { Name = "Tập Đoàn Thiết Bị An Ninh & Giám Sát Hikvision VN", Phone = "0912889900", Email = "security.hik@hikvision.vn", Address = "104 Phổ Quang, Phường 2, Tân Bình, TP.HCM" },
                new Supplier { Name = "Nội Thất Văn Phòng & Kho Bãi Hòa Phát Corp", Phone = "0973445566", Email = "hoaphat.furniture@hoaphat.com.vn", Address = "KCN Sóng Thần 2, Dĩ An, Bình Dương" },
                new Supplier { Name = "Công Ty Cổ Phần Nông Sản & Đồ Uống Heritage Farm", Phone = "0989223344", Email = "heritagefarm.vn@gmail.com", Address = "45 Trần Phú, Phường 4, TP. Đà Lạt, Lâm Đồng" },
                new Supplier { Name = "Tổng Kho Văn Phòng Phẩm & Giấy In Vĩnh Tiến", Phone = "0908778899", Email = "vinhtien.stationery@gmail.com", Address = "354 Bến Vân Đồn, Phường 1, Quận 4, TP.HCM" },
                new Supplier { Name = "Công Ty TNHH Dụng Cụ Kỹ Thuật Bosch & Makita VN", Phone = "0938445566", Email = "boschmakita.support@gmail.com", Address = "KCN Amata, Long Bình, TP. Biên Hòa, Đồng Nai" },
                new Supplier { Name = "Nhà Máy Sơn Kansai & Chống Thấm Sika Tech", Phone = "0916778899", Email = "sika.kansai.tech@gmail.com", Address = "KCN Tiên Sơn, Tiên Du, Bắc Ninh" },
                new Supplier { Name = "Nhà Phân Phối Thiết Bị Chiếu Sáng Philips Lighting VN", Phone = "0948223311", Email = "lighting.philips@philipsdist.vn", Address = "12 Láng Hạ, Thành Công, Ba Đình, Hà Nội" },
                new Supplier { Name = "Công Ty TNHH Giải Pháp Nhà Thông Minh SmartLife Tech", Phone = "0909667788", Email = "contact@smartlifetech.vn", Address = "68 Song Hành, An Phú, TP. Thủ Đức, TP.HCM" }
            };

            context.Suppliers.AddRange(suppliers);
            context.SaveChanges();
        }

        private static void SeedCustomers(AppDbContext context)
        {
            if (context.Customers.Any()) return;

            var customers = new List<Customer>
            {
                // Khách lẻ & VIP
                new Customer { Name = "Nguyễn Văn Tuấn", Phone = "0912345678", Email = "tuan.nguyen@gmail.com", Address = "45 Lê Lợi, Phường Bến Nghé, Quận 1, TP.HCM" },
                new Customer { Name = "Trần Thị Mai Phương", Phone = "0988765432", Email = "maiphuong.tran@gmail.com", Address = "120 Hai Bà Trưng, Ba Đình, Hà Nội" },
                new Customer { Name = "Phạm Thu Hương", Phone = "0945666777", Email = "thuhuong.pham@gmail.com", Address = "15 Nguyễn Thị Minh Khai, Đa Kao, Quận 1, TP.HCM" },
                new Customer { Name = "Lê Hoàng Nam", Phone = "0978111222", Email = "hoangnam.le@gmail.com", Address = "86 Trần Thái Tông, Dịch Vọng Hậu, Cầu Giấy, Hà Nội" },
                new Customer { Name = "Vũ Minh Trí", Phone = "0935333444", Email = "minhtri.vu@gmail.com", Address = "12 Bạch Đằng, Thạch Thang, Hải Châu, Đà Nẵng" },
                new Customer { Name = "Đỗ Thanh Hằng", Phone = "0917444555", Email = "thanhhang.do@gmail.com", Address = "28 Điện Biên Phủ, Phường 15, Bình Thạnh, TP.HCM" },
                new Customer { Name = "Hoàng Quốc Bảo", Phone = "0939888999", Email = "quocbao.hoang@gmail.com", Address = "154 30 Tháng 4, Hưng Lợi, Ninh Kiều, Cần Thơ" },
                new Customer { Name = "Ngô Bích Ngọc", Phone = "0946222111", Email = "bichngoc.ngo@gmail.com", Address = "68 Nguyễn Thị Thập, Tân Phú, Quận 7, TP.HCM" },
                new Customer { Name = "Đặng Đình Khoa", Phone = "0982333555", Email = "dinhkhoa.dang@gmail.com", Address = "19 Đặng Văn Bi, Trường Thọ, TP. Thủ Đức, TP.HCM" },
                new Customer { Name = "Bùi Ánh Tuyết", Phone = "0913999444", Email = "anhtuyet.bui@gmail.com", Address = "47 Cầu Đất, Ngô Quyền, Hải Phòng" },
                new Customer { Name = "Nguyễn Trọng Khang", Phone = "0975888111", Email = "trongkhang.nguyen@gmail.com", Address = "112 Phạm Văn Thuận, Tân Mai, TP. Biên Hòa, Đồng Nai" },
                new Customer { Name = "Trương Mỹ Linh", Phone = "0943111888", Email = "mylinh.truong@gmail.com", Address = "89 Trần Hưng Đạo, Mỹ Bình, TP. Long Xuyên, An Giang" },

                // Đại lý & Cửa hàng bán lẻ
                new Customer { Name = "Chuỗi Cửa Hàng Bán Lẻ Phúc Lộc (Lê Hoàng Phúc)", Phone = "0933222111", Email = "phucloc.store@gmail.com", Address = "78 Trần Hưng Đạo, Ninh Kiều, Cần Thơ" },
                new Customer { Name = "Đại Lý Điện Máy & Gia Dụng Ánh Dương", Phone = "0962333444", Email = "anhduong.store@gmail.com", Address = "102 Lạch Tray, Ngô Quyền, Hải Phòng" },
                new Customer { Name = "Cửa Hàng Kim Khí & Dụng Cụ Nam Long", Phone = "0908666555", Email = "namlong.tools@gmail.com", Address = "450 Kinh Dương Vương, An Lạc, Bình Tân, TP.HCM" },
                new Customer { Name = "Trung Tâm Vật Liệu Xây Dựng Miền Trung", Phone = "0914222333", Email = "vlxd.mientrung@gmail.com", Address = "178 Tôn Đức Thắng, Hòa Minh, Liên Chiểu, Đà Nẵng" },
                new Customer { Name = "Cửa Hàng Thiết Bị Điện & Nước Tuấn Tú", Phone = "0968777666", Email = "tuantu.electric@gmail.com", Address = "312 Giải Phóng, Phương Liệt, Thanh Xuân, Hà Nội" },
                new Customer { Name = "Siêu Thị Điện Máy Tân Thành", Phone = "0907111333", Email = "tanthanh.dienmay@gmail.com", Address = "55 Đại Lộ Bình Dương, Thủ Dầu Một, Bình Dương" },
                new Customer { Name = "Chuỗi Cà Phê & Bánh The Daily Coffee", Phone = "0938666888", Email = "purchasing@thedailycoffee.vn", Address = "98 Thảo Điền, TP. Thủ Đức, TP.HCM" },
                new Customer { Name = "Cửa Hàng Âm Thanh Pro Sound Tech", Phone = "0934777111", Email = "prosound.hanoi@gmail.com", Address = "145 Phố Vọng, Đồng Tâm, Hai Bà Trưng, Hà Nội" },
                new Customer { Name = "Đại Lý Đèn LED & Thiết Bị Tân Thịnh", Phone = "0965888222", Email = "tanthinh.led@gmail.com", Address = "220 Ba Cu, Phường 3, TP. Vũng Tàu" },
                new Customer { Name = "Tiệm Phụ Kiện Điện Tử FastTech", Phone = "0909555111", Email = "fasttech.store@gmail.com", Address = "82 Nguyễn Gia Trí, Phường 25, Bình Thạnh, TP.HCM" },
                new Customer { Name = "Cửa Hàng Thiết Bị Mạng & Camera Gia Định", Phone = "0984666333", Email = "giadinh.cctv@gmail.com", Address = "35 Hoàng Hoa Thám, Phường 13, Tân Bình, TP.HCM" },
                new Customer { Name = "Cửa Hàng Đồ Gia Dụng Tiện Ích Minh Châu", Phone = "0931222888", Email = "minhchau.store@gmail.com", Address = "65 Quang Trung, Vạn Thắng, TP. Nha Trang" },
                new Customer { Name = "Siêu Thị MiniMart 24/7 An Bình", Phone = "0919444666", Email = "anbinh.mart247@gmail.com", Address = "28 Lý Thái Tổ, Phường Ninh Xá, TP. Bắc Ninh" },

                // Doanh nghiệp & Công ty xây dựng
                new Customer { Name = "Công ty CP Đầu Tư & Xây Dựng Khang Điền", Phone = "0908999888", Email = "contact@khangdiencons.vn", Address = "KĐT Sala, Mai Chí Thọ, TP. Thủ Đức, TP.HCM" },
                new Customer { Name = "Công ty TNHH Công Nghệ FPT Software", Phone = "0909123456", Email = "procurement@fpt-software.com", Address = "Khu Công Nghệ Cao, TP. Thủ Đức, TP.HCM" },
                new Customer { Name = "Xí Nghiệp Thi Công Cơ Điện Hải Phát", Phone = "0915888999", Email = "codien.haiphat@gmail.com", Address = "34 Nguyễn Hữu Thọ, Cẩm Lệ, Đà Nẵng" },
                new Customer { Name = "Tập Đoàn Xây Dựng Hòa Bình Cons", Phone = "0903888777", Email = "vattu@hoabinhcorp.vn", Address = "235 Võ Thị Sáu, Phường Võ Thị Sáu, Quận 3, TP.HCM" },
                new Customer { Name = "Công ty CP Giải Pháp Công Nghệ Viettel IDC", Phone = "0983112233", Email = "infra@viettelidc.com.vn", Address = "Số 1 Giang Văn Minh, Kim Mã, Ba Đình, Hà Nội" },
                new Customer { Name = "Trường Quốc Tế Saigon South Academy", Phone = "0902999000", Email = "procurement@ssa.edu.vn", Address = "Nguyễn Đức Cảnh, Tân Phong, Quận 7, TP.HCM" },
                new Customer { Name = "Khách Sạn & Resort Golden Sand Phú Quốc", Phone = "0989555666", Email = "supply@goldensandresort.vn", Address = "Bãi Trường, Dương Tơ, TP. Phú Quốc, Kiên Giang" },
                new Customer { Name = "Nhà Máy Sản Xuất Foxconn Việt Nam", Phone = "0971222444", Email = "warehouse.vn@foxconn.com", Address = "KCN Quang Châu, Việt Yên, Bắc Giang" },
                new Customer { Name = "Công Ty TNHH Logistics Vận Tải Đông Á", Phone = "0906333777", Email = "ops@donga-logistics.vn", Address = "Cảng Chùa Vẽ, Đông Hải 1, Hải An, Hải Phòng" },
                new Customer { Name = "Trung Tâm Y Tế Đa Khoa Hoàn Mỹ", Phone = "0918555222", Email = "vattu.hoanmy@hoanmy.com", Address = "60-60A Phan Xích Long, Phường 1, Phú Nhuận, TP.HCM" }
            };

            context.Customers.AddRange(customers);
            context.SaveChanges();
        }

        private static void SeedProducts(AppDbContext context)
        {
            if (context.Products.Any()) return;

            var cats = context.Categories.ToList();
            if (!cats.Any()) return;

            int catTech = cats.FirstOrDefault(c => c.Name.Contains("Điện tử"))?.Id ?? cats[0].Id;
            int catAudio = cats.FirstOrDefault(c => c.Name.Contains("Âm thanh"))?.Id ?? cats[0].Id;
            int catHome = cats.FirstOrDefault(c => c.Name.Contains("gia dụng"))?.Id ?? cats[0].Id;
            int catKitchen = cats.FirstOrDefault(c => c.Name.Contains("Nhà bếp"))?.Id ?? cats[0].Id;
            int catMaterial = cats.FirstOrDefault(c => c.Name.Contains("Vật liệu"))?.Id ?? cats[0].Id;
            int catTools = cats.FirstOrDefault(c => c.Name.Contains("Dụng cụ"))?.Id ?? cats[0].Id;
            int catElectric = cats.FirstOrDefault(c => c.Name.Contains("Chiếu sáng"))?.Id ?? cats[0].Id;
            int catNetwork = cats.FirstOrDefault(c => c.Name.Contains("Mạng"))?.Id ?? cats[0].Id;
            int catSecurity = cats.FirstOrDefault(c => c.Name.Contains("An ninh"))?.Id ?? cats[0].Id;
            int catFurniture = cats.FirstOrDefault(c => c.Name.Contains("Nội thất"))?.Id ?? cats[0].Id;
            int catFood = cats.FirstOrDefault(c => c.Name.Contains("Thực phẩm"))?.Id ?? cats[0].Id;
            int catStationery = cats.FirstOrDefault(c => c.Name.Contains("Văn phòng phẩm"))?.Id ?? cats[0].Id;

            var now = DateTime.UtcNow;

            var products = new List<Product>
            {
                // ========== DANH MỤC 1: ĐIỆN TỬ & CÔNG NGHỆ ==========
                new Product { Sku = "TECH-IP15PM", Name = "Điện thoại Apple iPhone 15 Pro Max 256GB Titan Tự Nhiên", CategoryId = catTech, Price = 29990000, CostPrice = 24500000, MinStockLevel = 5, ImageUrl = "/uploads/products/p1.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TECH-MAC-M3", Name = "Laptop Apple MacBook Air 13 inch M3 (8GB/256GB)", CategoryId = catTech, Price = 26490000, CostPrice = 21800000, MinStockLevel = 4, ImageUrl = "/uploads/products/p2.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TECH-LOGI-MX3S", Name = "Chuột không dây Logitech MX Master 3S Ergonomic", CategoryId = catTech, Price = 2450000, CostPrice = 1890000, MinStockLevel = 10, ImageUrl = "/uploads/products/p2.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TECH-DELL-U27", Name = "Màn hình đồ họa Dell UltraSharp 27 inch 4K (U2723QE)", CategoryId = catTech, Price = 11800000, CostPrice = 9500000, MinStockLevel = 3, ImageUrl = "/uploads/products/p3.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TECH-IPAD-AIR", Name = "Máy tính bảng iPad Air 11 inch M2 Wi-Fi 128GB", CategoryId = catTech, Price = 16490000, CostPrice = 13500000, MinStockLevel = 4, ImageUrl = "/uploads/products/p1.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TECH-KEYCHRON-Q1", Name = "Bàn phím cơ không dây Keychron Q1 Pro Red Switch", CategoryId = catTech, Price = 4250000, CostPrice = 3300000, MinStockLevel = 5, ImageUrl = "/uploads/products/p3.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TECH-SSD-990PRO", Name = "Ổ cứng SSD Samsung 990 Pro 2TB PCIe Gen 4.0 NVMe", CategoryId = catTech, Price = 4850000, CostPrice = 3850000, MinStockLevel = 8, ImageUrl = "/uploads/products/p2.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TECH-RAM-FURY32", Name = "RAM máy tính Kingston FURY Beast RGB DDR5 32GB (2x16GB)", CategoryId = catTech, Price = 2950000, CostPrice = 2300000, MinStockLevel = 6, ImageUrl = "/uploads/products/p3.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TECH-ASUS-240HZ", Name = "Màn hình Gaming Asus ROG Strix 25 inch 240Hz Fast IPS", CategoryId = catTech, Price = 8690000, CostPrice = 6900000, MinStockLevel = 4, ImageUrl = "/uploads/products/p1.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TECH-ANKER-HUB", Name = "Bộ chia cổng Anker PowerExpand 7-in-1 USB-C PD 100W", CategoryId = catTech, Price = 1150000, CostPrice = 850000, MinStockLevel = 10, ImageUrl = "/uploads/products/p2.jpg", CreatedAt = now.AddDays(-40) },

                // ========== DANH MỤC 2: ÂM THANH & PHỤ KIỆN ==========
                new Product { Sku = "AUD-AIRPODS-P2", Name = "Tai nghe chống ồn Apple AirPods Pro 2 USB-C MagSafe", CategoryId = catAudio, Price = 5690000, CostPrice = 4450000, MinStockLevel = 8, ImageUrl = "/uploads/products/p4.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "AUD-JBL-CHG5", Name = "Loa di động Bluetooth JBL Charge 5 chống nước IP67", CategoryId = catAudio, Price = 3490000, CostPrice = 2700000, MinStockLevel = 5, ImageUrl = "/uploads/products/p5.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "AUD-SONY-1000XM5", Name = "Tai nghe chụp tai chống ồn Sony WH-1000XM5 Hi-Res", CategoryId = catAudio, Price = 7990000, CostPrice = 6200000, MinStockLevel = 4, ImageUrl = "/uploads/products/p6.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "AUD-MARSHALL-ST3", Name = "Loa Bluetooth Marshall Stanmore III thiết kế cổ điển", CategoryId = catAudio, Price = 8990000, CostPrice = 7100000, MinStockLevel = 3, ImageUrl = "/uploads/products/p5.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "AUD-SAMSUNG-Q990", Name = "Dàn loa thanh Soundbar Samsung HW-Q990C 11.1.4 kênh", CategoryId = catAudio, Price = 17900000, CostPrice = 14200000, MinStockLevel = 2, ImageUrl = "/uploads/products/p4.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "AUD-SENN-HD600", Name = "Tai nghe kiểm âm chuyên nghiệp Sennheiser HD 600", CategoryId = catAudio, Price = 9200000, CostPrice = 7400000, MinStockLevel = 3, ImageUrl = "/uploads/products/p6.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "AUD-SHURE-SM7B", Name = "Microphone thu âm chuyên nghiệp Shure SM7B Cardioid", CategoryId = catAudio, Price = 10800000, CostPrice = 8600000, MinStockLevel = 2, ImageUrl = "/uploads/products/p4.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "AUD-BOSE-FLEX", Name = "Loa Bluetooth Bose SoundLink Flex nhỏ gọn chống va đập", CategoryId = catAudio, Price = 3690000, CostPrice = 2850000, MinStockLevel = 5, ImageUrl = "/uploads/products/p5.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "AUD-HYPERX-C3", Name = "Tai nghe Gaming HyperX Cloud III chuẩn âm DTS Headphone:X", CategoryId = catAudio, Price = 2190000, CostPrice = 1680000, MinStockLevel = 6, ImageUrl = "/uploads/products/p6.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "AUD-DALTON-15G", Name = "Loa kéo di động Karaoke Dalton TS-15G600X công suất 600W", CategoryId = catAudio, Price = 6750000, CostPrice = 5200000, MinStockLevel = 3, ImageUrl = "/uploads/products/p5.jpg", CreatedAt = now.AddDays(-40) },

                // ========== DANH MỤC 3: ĐIỆN GIA DỤNG & ĐỜI SỐNG ==========
                new Product { Sku = "HOME-ECOVACS-T20", Name = "Robot hút bụi lau nhà thông minh Ecovacs Deebot T20 Omni", CategoryId = catHome, Price = 14500000, CostPrice = 11500000, MinStockLevel = 4, ImageUrl = "/uploads/products/p7.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "HOME-DYSON-HP09", Name = "Quạt lọc không khí bù ẩm Dyson Purifier Hot+Cool Formaldehyde", CategoryId = catHome, Price = 16900000, CostPrice = 13600000, MinStockLevel = 4, ImageUrl = "/uploads/products/p8.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "HOME-XIAOMI-TOW", Name = "Quạt tháp không cánh Xiaomi Smart Tower Fan 2 siêu êm", CategoryId = catHome, Price = 1890000, CostPrice = 1450000, MinStockLevel = 8, ImageUrl = "/uploads/products/p7.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "HOME-SHARP-D20A", Name = "Máy hút ẩm và sấy quần áo Sharp DW-D20A-W 20L/ngày", CategoryId = catHome, Price = 8450000, CostPrice = 6700000, MinStockLevel = 4, ImageUrl = "/uploads/products/p8.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "HOME-PHILIPS-GC", Name = "Bàn ủi hơi nước đứng Philips ComfortTouch GC557", CategoryId = catHome, Price = 3190000, CostPrice = 2450000, MinStockLevel = 5, ImageUrl = "/uploads/products/p9.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "HOME-COWAY-1009", Name = "Máy lọc không khí Coway AP-1009CH màng lọc Hepa 4 lớp", CategoryId = catHome, Price = 5490000, CostPrice = 4200000, MinStockLevel = 5, ImageUrl = "/uploads/products/p8.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "HOME-DREAME-T30", Name = "Máy hút bụi cầm tay không dây Dreame T30 lực hút 190AW", CategoryId = catHome, Price = 7290000, CostPrice = 5600000, MinStockLevel = 4, ImageUrl = "/uploads/products/p7.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "HOME-DYSON-HD08", Name = "Máy sấy tóc cao cấp Dyson Supersonic HD08 bảo vệ nhiệt", CategoryId = catHome, Price = 10990000, CostPrice = 8800000, MinStockLevel = 3, ImageUrl = "/uploads/products/p9.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "HOME-KAROFI-10L", Name = "Máy lọc nước RO nóng nguội lạnh Karofi KAD-D66 10 lõi", CategoryId = catHome, Price = 7850000, CostPrice = 6100000, MinStockLevel = 4, ImageUrl = "/uploads/products/p8.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "HOME-PANA-F60", Name = "Quạt trần thông minh Panasonic F-60WWK 5 cánh có remote", CategoryId = catHome, Price = 4950000, CostPrice = 3900000, MinStockLevel = 5, ImageUrl = "/uploads/products/p7.jpg", CreatedAt = now.AddDays(-40) },

                // ========== DANH MỤC 4: THIẾT BỊ NHÀ BẾP ==========
                new Product { Sku = "KIT-PHILIPS-AF", Name = "Nồi chiên không dầu Philips Essential Airfryer XL HD9270", CategoryId = catKitchen, Price = 2890000, CostPrice = 2200000, MinStockLevel = 6, ImageUrl = "/uploads/products/p9.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "KIT-BOSCH-PPI", Name = "Bếp từ đôi âm Bosch PPI82560MS mặt kính Schott Ceran", CategoryId = catKitchen, Price = 11900000, CostPrice = 9300000, MinStockLevel = 3, ImageUrl = "/uploads/products/p8.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "KIT-TOSHIBA-24L", Name = "Lò vi sóng có nướng đối lưu Toshiba ER-SGS24(S)VN 24L", CategoryId = catKitchen, Price = 2390000, CostPrice = 1850000, MinStockLevel = 5, ImageUrl = "/uploads/products/p9.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "KIT-VITAMIX-E310", Name = "Máy xay sinh tố công nghiệp Vitamix Explorian E310", CategoryId = catKitchen, Price = 9800000, CostPrice = 7800000, MinStockLevel = 2, ImageUrl = "/uploads/products/p7.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "KIT-ELMICH-5SET", Name = "Bộ nồi chảo inox nguyên khối Elmich Tri-Max 5 món cao cấp", CategoryId = catKitchen, Price = 3850000, CostPrice = 2950000, MinStockLevel = 6, ImageUrl = "/uploads/products/p9.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "KIT-ZOJIRUSHI-18", Name = "Nồi cơm điện cao tần Zojirushi NP-HBQ18 dung tích 1.8L", CategoryId = catKitchen, Price = 8650000, CostPrice = 6900000, MinStockLevel = 3, ImageUrl = "/uploads/products/p8.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "KIT-DELONGHI-EC", Name = "Máy pha cà phê Espresso Delonghi Dedica EC685.M", CategoryId = catKitchen, Price = 5990000, CostPrice = 4700000, MinStockLevel = 4, ImageUrl = "/uploads/products/p7.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "KIT-INSTANT-6L", Name = "Nồi áp suất điện đa năng Instant Pot Duo 7-in-1 5.7L", CategoryId = catKitchen, Price = 2990000, CostPrice = 2300000, MinStockLevel = 5, ImageUrl = "/uploads/products/p9.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "KIT-HUROM-H200", Name = "Máy ép chậm cao cấp Hurom Easy Series H200 giữ trọn dưỡng chất", CategoryId = catKitchen, Price = 9450000, CostPrice = 7500000, MinStockLevel = 3, ImageUrl = "/uploads/products/p8.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "KIT-BOSCH-SMS4", Name = "Máy rửa chén độc lập Bosch Serie 4 SMS46GI01P 12 bộ", CategoryId = catKitchen, Price = 15900000, CostPrice = 12800000, MinStockLevel = 2, ImageUrl = "/uploads/products/p7.jpg", CreatedAt = now.AddDays(-195) }, // Ứ đọng > 180 ngày

                // ========== DANH MỤC 5: VẬT LIỆU XÂY DỰNG & SƠN ==========
                new Product { Sku = "MAT-XMHATIEN-50K", Name = "Xi măng Hà Tiên Đa Dụng PCB40 (Bao 50kg)", CategoryId = catMaterial, Price = 92000, CostPrice = 75000, MinStockLevel = 50, ImageUrl = "/uploads/products/p10.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "MAT-DULUX-5L", Name = "Sơn nội thất cao cấp Dulux EasyClean lau chùi hiệu quả 5L", CategoryId = catMaterial, Price = 580000, CostPrice = 450000, MinStockLevel = 15, ImageUrl = "/uploads/products/p11.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "MAT-KOVA-CT11A", Name = "Sơn chống thấm ngoại thất cao cấp Kova CT-11A Plus thùng 20kg", CategoryId = catMaterial, Price = 2150000, CostPrice = 1720000, MinStockLevel = 10, ImageUrl = "/uploads/products/p11.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "MAT-WEBER-FIX", Name = "Keo dán gạch và đá cao cấp Weber.tai Fix bao 25kg", CategoryId = catMaterial, Price = 260000, CostPrice = 205000, MinStockLevel = 20, ImageUrl = "/uploads/products/p12.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "MAT-JOTUN-PUTTY", Name = "Bột trét tường ngoại thất bền màu Jotun Exterior Putty 40kg", CategoryId = catMaterial, Price = 385000, CostPrice = 300000, MinStockLevel = 25, ImageUrl = "/uploads/products/p10.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "MAT-HOAPHAT-D10", Name = "Thép gân xây dựng Hòa Phát D10 tiêu chuẩn TCVN (Cuộn 100m)", CategoryId = catMaterial, Price = 1350000, CostPrice = 1120000, MinStockLevel = 15, ImageUrl = "/uploads/products/p12.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "MAT-DONGTAM-60", Name = "Gạch lát nền Granite Đồng Tâm 60x60 bóng kiếng (Thùng 4 viên)", CategoryId = catMaterial, Price = 295000, CostPrice = 230000, MinStockLevel = 30, ImageUrl = "/uploads/products/p10.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "MAT-SIKA-LATEX", Name = "Phụ gia chống thấm và kết nối vữa Sika Latex TH can 5L", CategoryId = catMaterial, Price = 345000, CostPrice = 270000, MinStockLevel = 20, ImageUrl = "/uploads/products/p11.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "MAT-FIBER-MESH", Name = "Lưới sợi thủy tinh gia cường chống nứt tường 5x5mm (Cuộn 50m)", CategoryId = catMaterial, Price = 240000, CostPrice = 185000, MinStockLevel = 20, ImageUrl = "/uploads/products/p12.jpg", CreatedAt = now.AddDays(-260) }, // Ứ đọng > 180 ngày
                new Product { Sku = "MAT-DULUX-18L", Name = "Sơn lót chống kiềm ngoại thất Dulux Weathershield thùng 18L", CategoryId = catMaterial, Price = 2650000, CostPrice = 2100000, MinStockLevel = 8, ImageUrl = "/uploads/products/p11.jpg", CreatedAt = now.AddDays(-40) },

                // ========== DANH MỤC 6: DỤNG CỤ CẦM TAY & KIM KHÍ ==========
                new Product { Sku = "TOOL-MAKITA-DHP", Name = "Máy khoan pin động lực búa Makita DHP484RTE 18V không chổi than", CategoryId = catTools, Price = 3250000, CostPrice = 2550000, MinStockLevel = 5, ImageUrl = "/uploads/products/p13.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TOOL-BOSCH-GSR", Name = "Máy vặn vít chuyên nghiệp dùng pin Bosch GSR 120-LI", CategoryId = catTools, Price = 1650000, CostPrice = 1280000, MinStockLevel = 6, ImageUrl = "/uploads/products/p14.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TOOL-STANLEY-BOX", Name = "Bộ dụng cụ cơ khí cầm tay 96 món chuyên nghiệp Stanley", CategoryId = catTools, Price = 1850000, CostPrice = 1420000, MinStockLevel = 5, ImageUrl = "/uploads/products/p15.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TOOL-MAKITA-9553", Name = "Máy mài góc cầm tay Makita 9553NB công suất 710W đá 100mm", CategoryId = catTools, Price = 1150000, CostPrice = 890000, MinStockLevel = 8, ImageUrl = "/uploads/products/p13.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TOOL-TAJIMA-75M", Name = "Thước cuộn thép tự động hãm Tajima Hi-Lock 7.5m chuẩn Nhật", CategoryId = catTools, Price = 220000, CostPrice = 165000, MinStockLevel = 20, ImageUrl = "/uploads/products/p15.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TOOL-YQK-300", Name = "Kìm ép cos thủy lực chuyên dụng YQK-300 dải ép 16-300mm2", CategoryId = catTools, Price = 1350000, CostPrice = 1050000, MinStockLevel = 4, ImageUrl = "/uploads/products/p14.jpg", CreatedAt = now.AddDays(-135) }, // Tồn lâu > 90 ngày
                new Product { Sku = "TOOL-TOTAL-HEX", Name = "Bộ cờ lê lục giác bông 9 cây Total THT106392 thép CR-V", CategoryId = catTools, Price = 145000, CostPrice = 105000, MinStockLevel = 25, ImageUrl = "/uploads/products/p15.jpg", CreatedAt = now.AddDays(-105) }, // Tồn lâu > 90 ngày
                new Product { Sku = "TOOL-DEWALT-SAW", Name = "Máy cưa lọng pin cầm tay Dewalt DCS334N 18V XR Brushless", CategoryId = catTools, Price = 3890000, CostPrice = 3050000, MinStockLevel = 3, ImageUrl = "/uploads/products/p13.jpg", CreatedAt = now.AddDays(-210) }, // Ứ đọng > 180 ngày
                new Product { Sku = "TOOL-BOSCH-DRILL", Name = "Bộ mũi khoan đa năng Bosch CYL-4 Multi Construction 7 món", CategoryId = catTools, Price = 320000, CostPrice = 240000, MinStockLevel = 15, ImageUrl = "/uploads/products/p14.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "TOOL-SCREW-BOX", Name = "Hộp ốc vít tắc kê nở nhựa đa năng 500 chi tiết đủ size", CategoryId = catTools, Price = 160000, CostPrice = 115000, MinStockLevel = 30, ImageUrl = "/uploads/products/p15.jpg", CreatedAt = now.AddDays(-40) },

                // ========== DANH MỤC 7: THIẾT BỊ CHIẾU SÁNG & ĐIỆN NƯỚC ==========
                new Product { Sku = "ELEC-RANGDONG-20W", Name = "Bóng đèn LED Bulb Rạng Đông 20W siêu sáng tiết kiệm điện", CategoryId = catElectric, Price = 65000, CostPrice = 48000, MinStockLevel = 30, ImageUrl = "/uploads/products/p16.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "ELEC-PANASONIC-CB", Name = "Aptomat tự động chống giật Panasonic RCBO 32A 30mA", CategoryId = catElectric, Price = 385000, CostPrice = 295000, MinStockLevel = 15, ImageUrl = "/uploads/products/p17.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "ELEC-CADIVI-2X25", Name = "Cuộn dây cáp điện đôi CADIVI VCmd 2x2.5 (Cuộn 100m chuẩn)", CategoryId = catElectric, Price = 1250000, CostPrice = 990000, MinStockLevel = 10, ImageUrl = "/uploads/products/p18.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "ELEC-DUHAL-PANEL", Name = "Đèn LED Panel âm trần Duhal 600x600 48W ánh sáng trắng", CategoryId = catElectric, Price = 420000, CostPrice = 320000, MinStockLevel = 12, ImageUrl = "/uploads/products/p16.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "ELEC-KINGLED-12W", Name = "Đèn rọi ray gắn tường xoay 360 độ KingLED 12W chiếu điểm", CategoryId = catElectric, Price = 245000, CostPrice = 185000, MinStockLevel = 15, ImageUrl = "/uploads/products/p17.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "ELEC-BINHMINH-27", Name = "Ống nhựa PVC cứng Bình Minh phi 27 C2 (Cây 4m)", CategoryId = catElectric, Price = 48000, CostPrice = 36000, MinStockLevel = 40, ImageUrl = "/uploads/products/p18.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "ELEC-MIHA-VALVE", Name = "Van khóa đồng tay gạt cao cấp Minh Hòa MIHA D21", CategoryId = catElectric, Price = 115000, CostPrice = 85000, MinStockLevel = 25, ImageUrl = "/uploads/products/p17.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "ELEC-SCHNEIDER-SW", Name = "Bộ công tắc đơn 1 chiều tràn viền Schneider AvatarOn A trắng", CategoryId = catElectric, Price = 75000, CostPrice = 55000, MinStockLevel = 30, ImageUrl = "/uploads/products/p16.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "ELEC-SOLAR-200W", Name = "Đèn pha năng lượng mặt trời JD Solar 200W IP67 chống nước", CategoryId = catElectric, Price = 1150000, CostPrice = 880000, MinStockLevel = 8, ImageUrl = "/uploads/products/p18.jpg", CreatedAt = now.AddDays(-110) }, // Tồn lâu > 90 ngày
                new Product { Sku = "ELEC-NANO-TAPE", Name = "Lốc 10 cuộn băng keo điện chống cháy Nano cách điện cao thế", CategoryId = catElectric, Price = 85000, CostPrice = 62000, MinStockLevel = 20, ImageUrl = "/uploads/products/p16.jpg", CreatedAt = now.AddDays(-40) },

                // ========== DANH MỤC 8: THIẾT BỊ MẠNG & VIỄN THÔNG ==========
                new Product { Sku = "NET-ASUS-AX58U", Name = "Router Wi-Fi 6 ASUS RT-AX58U AX3000 băng tần kép AiMesh", CategoryId = catNetwork, Price = 2590000, CostPrice = 2050000, MinStockLevel = 5, ImageUrl = "/uploads/products/p2.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "NET-RUIJIE-POE", Name = "Switch PoE Gigabit 8 cổng Ruijie Reyee RG-ES108GD-P 120W", CategoryId = catNetwork, Price = 1750000, CostPrice = 1380000, MinStockLevel = 6, ImageUrl = "/uploads/products/p3.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "NET-AMP-CAT6", Name = "Thùng cáp mạng CommScope AMP Cat6 UTP 23AWG (Cuộn 305m)", CategoryId = catNetwork, Price = 2850000, CostPrice = 2280000, MinStockLevel = 8, ImageUrl = "/uploads/products/p1.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "NET-DRAYTEK-2926", Name = "Router cân bằng tải doanh nghiệp DrayTek Vigor2926 Dual-WAN", CategoryId = catNetwork, Price = 4250000, CostPrice = 3450000, MinStockLevel = 4, ImageUrl = "/uploads/products/p2.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "NET-TPLINK-EAP", Name = "Bộ phát Wi-Fi gắn trần TP-Link Omada EAP610 AX1800 Gigabit", CategoryId = catNetwork, Price = 2150000, CostPrice = 1680000, MinStockLevel = 6, ImageUrl = "/uploads/products/p3.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "NET-RJ45-GOLD", Name = "Hộp 100 đầu bấm hạt mạng RJ45 Cat6 CommScope chân mạ vàng", CategoryId = catNetwork, Price = 280000, CostPrice = 210000, MinStockLevel = 15, ImageUrl = "/uploads/products/p1.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "NET-RACK-6U", Name = "Tủ mạng Rack treo tường 6U sâu 400mm cửa mica quạt thông gió", CategoryId = catNetwork, Price = 750000, CostPrice = 580000, MinStockLevel = 5, ImageUrl = "/uploads/products/p2.jpg", CreatedAt = now.AddDays(-280) }, // Ứ đọng > 180 ngày
                new Product { Sku = "NET-DINTEK-PLIER", Name = "Kìm bấm mạng chuyên dụng Dintek Cat5e/Cat6 đa năng trợ lực", CategoryId = catNetwork, Price = 450000, CostPrice = 350000, MinStockLevel = 10, ImageUrl = "/uploads/products/p3.jpg", CreatedAt = now.AddDays(-125) }, // Tồn lâu > 90 ngày
                new Product { Sku = "NET-OPTIC-CONV", Name = "Bộ chuyển đổi quang điện Media Converter Gigabit TP-Link", CategoryId = catNetwork, Price = 590000, CostPrice = 460000, MinStockLevel = 8, ImageUrl = "/uploads/products/p1.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "NET-UGREEN-3M", Name = "Dây cáp mạng đúc sẵn Cat6 Ugreen dài 3m bọc dù chống nhiễu", CategoryId = catNetwork, Price = 75000, CostPrice = 52000, MinStockLevel = 25, ImageUrl = "/uploads/products/p2.jpg", CreatedAt = now.AddDays(-40) },

                // ========== DANH MỤC 9: THIẾT BỊ AN NINH & GIÁM SÁT ==========
                new Product { Sku = "SEC-HIK-4K", Name = "Camera ngoài trời Hikvision 4MP ColorVu có màu ban đêm", CategoryId = catSecurity, Price = 1350000, CostPrice = 1020000, MinStockLevel = 6, ImageUrl = "/uploads/products/p17.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "SEC-DAHUA-2MP", Name = "Camera IP hồng ngoại Dahua IPC 2MP tích hợp mic ghi âm", CategoryId = catSecurity, Price = 890000, CostPrice = 680000, MinStockLevel = 8, ImageUrl = "/uploads/products/p16.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "SEC-HIK-NVR8", Name = "Đầu ghi hình camera IP 8 kênh Hikvision 4K H.265+ chuẩn nén", CategoryId = catSecurity, Price = 2250000, CostPrice = 1750000, MinStockLevel = 4, ImageUrl = "/uploads/products/p17.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "SEC-WD-PURPLE4T", Name = "Ổ cứng chuyên dụng camera giám sát WD Purple 4TB 64MB Cache", CategoryId = catSecurity, Price = 2490000, CostPrice = 1950000, MinStockLevel = 6, ImageUrl = "/uploads/products/p16.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "SEC-EZVIZ-DB2", Name = "Chuông cửa thông minh không dây có camera Ezviz DB2C chuông rời", CategoryId = catSecurity, Price = 1650000, CostPrice = 1280000, MinStockLevel = 5, ImageUrl = "/uploads/products/p18.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "SEC-TUYA-ALARM", Name = "Bộ báo động chống trộm trung tâm không dây Tuya Wi-Fi GSM", CategoryId = catSecurity, Price = 1450000, CostPrice = 1100000, MinStockLevel = 5, ImageUrl = "/uploads/products/p17.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "SEC-KAADAS-K9", Name = "Khóa cửa thông minh vân tay Kaadas K9 Push-Pull cao cấp Đức", CategoryId = catSecurity, Price = 7800000, CostPrice = 6100000, MinStockLevel = 3, ImageUrl = "/uploads/products/p18.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "SEC-POWER-12V10", Name = "Nguồn tổng camera 12V 10A tổ ong quạt gió tản nhiệt tốt", CategoryId = catSecurity, Price = 185000, CostPrice = 135000, MinStockLevel = 15, ImageUrl = "/uploads/products/p16.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "SEC-CABLE-RG59", Name = "Cuộn cáp camera liền nguồn RG59 + 2C Sino đồng trục 100m", CategoryId = catSecurity, Price = 620000, CostPrice = 480000, MinStockLevel = 10, ImageUrl = "/uploads/products/p17.jpg", CreatedAt = now.AddDays(-240) }, // Ứ đọng > 180 ngày
                new Product { Sku = "SEC-SMOKE-ZIG", Name = "Cảm biến báo khói báo cháy thông minh Tuya Zigbee kèm còi 85dB", CategoryId = catSecurity, Price = 380000, CostPrice = 280000, MinStockLevel = 12, ImageUrl = "/uploads/products/p18.jpg", CreatedAt = now.AddDays(-140) }, // Tồn lâu > 90 ngày

                // ========== DANH MỤC 10: NỘI THẤT & KHO BÃI ==========
                new Product { Sku = "FUR-SIHOO-M57", Name = "Ghế công thái học Ergonomic Sihoo M57 đệm lưới đỡ thắt lưng 3D", CategoryId = catFurniture, Price = 3890000, CostPrice = 2950000, MinStockLevel = 5, ImageUrl = "/uploads/products/p14.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "FUR-DESK-MOTOR", Name = "Bàn làm việc nâng hạ thông minh 2 motor ErgoDesk mặt gỗ 1m4", CategoryId = catFurniture, Price = 6500000, CostPrice = 5100000, MinStockLevel = 3, ImageUrl = "/uploads/products/p15.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "FUR-RACK-4TIER", Name = "Kệ sắt V lỗ đa năng 4 tầng tải trọng 400kg (1m2 x 0.4m x 2m)", CategoryId = catFurniture, Price = 890000, CostPrice = 680000, MinStockLevel = 8, ImageUrl = "/uploads/products/p13.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "FUR-TROLLEY-150", Name = "Xe đẩy hàng 4 bánh sàn thép gấp gọn tải trọng 150kg bánh cao su", CategoryId = catFurniture, Price = 780000, CostPrice = 590000, MinStockLevel = 6, ImageUrl = "/uploads/products/p14.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "FUR-CHAIR-OFFICE", Name = "Ghế xoay văn phòng nhân viên lưng lưới ngả lưng Hòa Phát GL119", CategoryId = catFurniture, Price = 950000, CostPrice = 730000, MinStockLevel = 10, ImageUrl = "/uploads/products/p15.jpg", CreatedAt = now.AddDays(-120) }, // Tồn lâu > 90 ngày
                new Product { Sku = "FUR-PLASTIC-BIN", Name = "Thùng nhựa đặc sóng bít B2 chứa bulong ốc vít (45x28x17cm)", CategoryId = catFurniture, Price = 65000, CostPrice = 48000, MinStockLevel = 50, ImageUrl = "/uploads/products/p13.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "FUR-LOCKER-6DOOR", Name = "Tủ locker sắt sơn tĩnh điện 6 ngăn khóa riêng chống gỉ", CategoryId = catFurniture, Price = 2450000, CostPrice = 1920000, MinStockLevel = 3, ImageUrl = "/uploads/products/p14.jpg", CreatedAt = now.AddDays(-115) }, // Tồn lâu > 90 ngày
                new Product { Sku = "FUR-MEETING-24", Name = "Bàn họp văn phòng chân sắt mặt gỗ MFC tiêu chuẩn (2m4 x 1m2)", CategoryId = catFurniture, Price = 4200000, CostPrice = 3300000, MinStockLevel = 2, ImageUrl = "/uploads/products/p15.jpg", CreatedAt = now.AddDays(-220) }, // Ứ đọng > 180 ngày
                new Product { Sku = "FUR-PALLET-HEAVY", Name = "Kệ kho chứa hàng Pallet hạng nặng chân Omega Beam 2m5", CategoryId = catFurniture, Price = 3800000, CostPrice = 3050000, MinStockLevel = 4, ImageUrl = "/uploads/products/p13.jpg", CreatedAt = now.AddDays(-250) }, // Ứ đọng > 180 ngày
                new Product { Sku = "FUR-LAMP-LEDDESK", Name = "Đèn bàn làm việc chống cận thị cảm ứng đổi 5 màu Taotronics", CategoryId = catFurniture, Price = 620000, CostPrice = 470000, MinStockLevel = 10, ImageUrl = "/uploads/products/p15.jpg", CreatedAt = now.AddDays(-40) },

                // ========== DANH MỤC 11: THỰC PHẨM & ĐỒ UỐNG (CÓ DATE - ĐẦY ĐỦ CÁC TRƯỜNG HỢP) ==========
                // 1. Nhóm ĐÃ HẾT HẠN (EXPIRED: ExpiryDate < now)
                new Product { Sku = "FOOD-MILK-NUT12", Name = "Thùng 12 hộp sữa hạt hữu cơ Macca - Óc chó 137 Degrees 1L", CategoryId = catFood, Price = 980000, CostPrice = 760000, MinStockLevel = 8, ImageUrl = "/uploads/products/food3.jpg", ManufacturingDate = now.AddDays(-120), ExpiryDate = now.AddDays(-14), CreatedAt = now.AddDays(-120) }, // Đã hết hạn 14 ngày
                new Product { Sku = "FOOD-YOGURT-GREEK", Name = "Sữa chua Hy Lạp hữu cơ lên men tự nhiên Farmers Union 500g", CategoryId = catFood, Price = 145000, CostPrice = 105000, MinStockLevel = 10, ImageUrl = "/uploads/products/food2.jpg", ManufacturingDate = now.AddDays(-45), ExpiryDate = now.AddDays(-5), CreatedAt = now.AddDays(-45) }, // Đã hết hạn 5 ngày
                new Product { Sku = "FOOD-BREAD-WHOLE", Name = "Bánh mì ngũ cốc nguyên cám ăn kiêng không đường 400g", CategoryId = catFood, Price = 65000, CostPrice = 45000, MinStockLevel = 15, ImageUrl = "/uploads/products/food1.jpg", ManufacturingDate = now.AddDays(-20), ExpiryDate = now.AddDays(-2), CreatedAt = now.AddDays(-20) }, // Đã hết hạn 2 ngày
                new Product { Sku = "FOOD-SAUSAGE-GER", Name = "Xúc xích tiệt trùng xông khói Đức cao cấp gói 500g", CategoryId = catFood, Price = 180000, CostPrice = 135000, MinStockLevel = 10, ImageUrl = "/uploads/products/food3.jpg", ManufacturingDate = now.AddDays(-90), ExpiryDate = now.AddDays(-20), CreatedAt = now.AddDays(-90) }, // Đã hết hạn 20 ngày

                // 2. Nhóm SẮP HẾT HẠN (EXPIRING: ExpiryDate trong vòng <= 30 ngày)
                new Product { Sku = "FOOD-GRANOLA-500", Name = "Ngũ cốc Granola siêu hạt nướng mật ong ăn kiêng hũ 500g", CategoryId = catFood, Price = 165000, CostPrice = 120000, MinStockLevel = 20, ImageUrl = "/uploads/products/food1.jpg", ManufacturingDate = now.AddDays(-165), ExpiryDate = now.AddDays(14), CreatedAt = now.AddDays(-165) }, // Còn 14 ngày
                new Product { Sku = "FOOD-MAROU-85", Name = "Thanh socola đen nguyên chất 85% Cacao Bến Tre Marou 80g", CategoryId = catFood, Price = 135000, CostPrice = 98000, MinStockLevel = 25, ImageUrl = "/uploads/products/food2.jpg", ManufacturingDate = now.AddDays(-340), ExpiryDate = now.AddDays(22), CreatedAt = now.AddDays(-340) }, // Còn 22 ngày
                new Product { Sku = "FOOD-JUICE-APPLE", Name = "Nước ép táo nguyên chất hữu cơ Martinelli chai thủy tinh 1L", CategoryId = catFood, Price = 185000, CostPrice = 140000, MinStockLevel = 15, ImageUrl = "/uploads/products/food1.jpg", ManufacturingDate = now.AddDays(-355), ExpiryDate = now.AddDays(7), CreatedAt = now.AddDays(-355) }, // Còn 7 ngày
                new Product { Sku = "FOOD-CHEESE-MOZZ", Name = "Phô mai khối tự nhiên Mozzarella Anchor New Zealand 1kg", CategoryId = catFood, Price = 275000, CostPrice = 210000, MinStockLevel = 10, ImageUrl = "/uploads/products/food3.jpg", ManufacturingDate = now.AddDays(-75), ExpiryDate = now.AddDays(18), CreatedAt = now.AddDays(-75) }, // Còn 18 ngày
                new Product { Sku = "FOOD-BUTTER-LURPAK", Name = "Bơ lạt tự nhiên Lurpak Đan Mạch cao cấp hộp 250g", CategoryId = catFood, Price = 125000, CostPrice = 92000, MinStockLevel = 15, ImageUrl = "/uploads/products/food2.jpg", ManufacturingDate = now.AddDays(-80), ExpiryDate = now.AddDays(4), CreatedAt = now.AddDays(-80) }, // Còn 4 ngày

                // 3. Nhóm HẠN SỬ DỤNG AN TOÀN (SAFE EXPIRY: HSD xa từ 6 tháng - 2 năm)
                new Product { Sku = "FOOD-COFFEE-1KG", Name = "Cà phê hạt đặc sản Arabica Cầu Đất rang mộc gói 1kg", CategoryId = catFood, Price = 320000, CostPrice = 240000, MinStockLevel = 15, ImageUrl = "/uploads/products/food1.jpg", ManufacturingDate = now.AddDays(-20), ExpiryDate = now.AddDays(340), CreatedAt = now.AddDays(-20) },
                new Product { Sku = "FOOD-TEA-OOLONG", Name = "Trà Ô Long Kim Tuyên hảo hạng hộp thiếc quà tặng 500g", CategoryId = catFood, Price = 450000, CostPrice = 340000, MinStockLevel = 12, ImageUrl = "/uploads/products/food2.jpg", ManufacturingDate = now.AddDays(-25), ExpiryDate = now.AddDays(700), CreatedAt = now.AddDays(-25) },
                new Product { Sku = "FOOD-CASHEW-SALT", Name = "Hạt điều vỏ lụa rang muối Bình Phước loại A hũ 500g", CategoryId = catFood, Price = 175000, CostPrice = 130000, MinStockLevel = 20, ImageUrl = "/uploads/products/food1.jpg", ManufacturingDate = now.AddDays(-30), ExpiryDate = now.AddDays(330), CreatedAt = now.AddDays(-30) },
                new Product { Sku = "FOOD-BIRDNEST-50", Name = "Tổ yến sào tinh chế thượng hạng Khánh Hòa hộp quà 50g", CategoryId = catFood, Price = 2850000, CostPrice = 2200000, MinStockLevel = 5, ImageUrl = "/uploads/products/food2.jpg", ManufacturingDate = now.AddDays(-40), ExpiryDate = now.AddDays(690), CreatedAt = now.AddDays(-40) },
                new Product { Sku = "FOOD-HONEY-1L", Name = "Mật ong hoa rừng nguyên chất Đắk Lắk chai thủy tinh 1L", CategoryId = catFood, Price = 290000, CostPrice = 215000, MinStockLevel = 15, ImageUrl = "/uploads/products/food3.jpg", ManufacturingDate = now.AddDays(-35), ExpiryDate = now.AddDays(695), CreatedAt = now.AddDays(-35) },
                new Product { Sku = "FOOD-MONSTER-24", Name = "Thùng 24 lon nước tăng lực Monster Energy đen 355ml", CategoryId = catFood, Price = 680000, CostPrice = 520000, MinStockLevel = 10, ImageUrl = "/uploads/products/food3.jpg", ManufacturingDate = now.AddDays(-45), ExpiryDate = now.AddDays(500), CreatedAt = now.AddDays(-45) },

                // ========== DANH MỤC 12: VĂN PHÒNG PHẨM & TIÊU HAO ==========
                new Product { Sku = "STA-DOUBLEA-70G", Name = "Thùng 5 ram giấy in văn phòng cao cấp Double A A4 70gsm", CategoryId = catStationery, Price = 385000, CostPrice = 300000, MinStockLevel = 20, ImageUrl = "/uploads/products/p18.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "STA-KINGJIM-7CM", Name = "File bìa còng bật KingJim 7cm A4 xanh dương lưu trữ hồ sơ", CategoryId = catStationery, Price = 62000, CostPrice = 46000, MinStockLevel = 30, ImageUrl = "/uploads/products/p17.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "STA-HP-TONER85A", Name = "Hộp mực máy in laser HP LaserJet 85A chính hãng (CE285A)", CategoryId = catStationery, Price = 1450000, CostPrice = 1180000, MinStockLevel = 6, ImageUrl = "/uploads/products/p16.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "STA-TLONG-PEN20", Name = "Hộp 20 cây bút bi Thiên Long 0.5mm nét mảnh mực xanh", CategoryId = catStationery, Price = 95000, CostPrice = 68000, MinStockLevel = 40, ImageUrl = "/uploads/products/p18.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "STA-POSTIT-3M", Name = "Xấp giấy ghi chú vàng dạ quang Post-it 3M (76x76mm 100 tờ)", CategoryId = catStationery, Price = 35000, CostPrice = 24000, MinStockLevel = 50, ImageUrl = "/uploads/products/p17.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "STA-TAPE-CLEAR6", Name = "Cây 6 cuộn băng dính trong suốt đóng thùng bản lớn 5cm nặng 1.2kg", CategoryId = catStationery, Price = 120000, CostPrice = 88000, MinStockLevel = 25, ImageUrl = "/uploads/products/p16.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "STA-DELI-SHEET", Name = "Xấp 100 bìa lá nhựa trắng trong Deli A4 chống nước chống nhăn", CategoryId = catStationery, Price = 85000, CostPrice = 60000, MinStockLevel = 30, ImageUrl = "/uploads/products/p18.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "STA-CLIP-COMBO", Name = "Hộp kẹp bướm văn phòng kim loại mạ đen đủ size 19-25-32-51mm", CategoryId = catStationery, Price = 55000, CostPrice = 38000, MinStockLevel = 40, ImageUrl = "/uploads/products/p17.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "STA-CASIO-580VN", Name = "Máy tính khoa học Casio FX-580VN X chuẩn phòng thi Bộ GD", CategoryId = catStationery, Price = 720000, CostPrice = 560000, MinStockLevel = 8, ImageUrl = "/uploads/products/p16.jpg", CreatedAt = now.AddDays(-40) },
                new Product { Sku = "STA-NOTEBOOK-A5", Name = "Sổ tay bìa da PU cao cấp ghi chép A5 200 trang kèm quai cài bút", CategoryId = catStationery, Price = 145000, CostPrice = 105000, MinStockLevel = 20, ImageUrl = "/uploads/products/p18.jpg", CreatedAt = now.AddDays(-40) }
            };

            context.Products.AddRange(products);
            context.SaveChanges();
        }

        private static void SeedOrdersAndTransactions(AppDbContext context)
        {
            if (context.Orders.Any()) return;

            var customers = context.Customers.ToList();
            var suppliers = context.Suppliers.ToList();
            var products = context.Products.ToList();

            if (!customers.Any() || !suppliers.Any() || !products.Any()) return;

            var now = DateTime.UtcNow;
            var pDict = products.ToDictionary(p => p.Sku, p => p);

            // Mapping Suppliers theo chuyên ngành
            var supTech = suppliers[0];       // DigiPro
            var supAudio = suppliers[1];      // SoundMax
            var supHome = suppliers[2];       // Sunhouse & Philips
            var supKitchen = suppliers[3];    // Elmich
            var supMaterial = suppliers[4];   // An Khang
            var supTools = suppliers[5];      // Phương Nam
            var supElectric = suppliers[6];   // Đại Phát
            var supNetwork = suppliers[7];    // Tân Tiến Network
            var supSecurity = suppliers[8];   // Hikvision
            var supFurniture = suppliers[9];  // Hòa Phát
            var supFood = suppliers[10];      // Heritage Farm
            var supStationery = suppliers[11];// Vĩnh Tiến
            var supToolsBosch = suppliers.Count > 12 ? suppliers[12] : supTools;
            var supSika = suppliers.Count > 13 ? suppliers[13] : supMaterial;
            var supPhilips = suppliers.Count > 14 ? suppliers[14] : supElectric;

            var transactions = new List<InventoryTransaction>();

            // Helper chọn supplier theo SKU
            Supplier GetSupplierForSku(string sku)
            {
                if (sku.StartsWith("TECH-")) return supTech;
                if (sku.StartsWith("AUD-")) return supAudio;
                if (sku.StartsWith("HOME-")) return supHome;
                if (sku.StartsWith("KIT-")) return supKitchen;
                if (sku.StartsWith("MAT-")) return sku.Contains("SIKA") ? supSika : supMaterial;
                if (sku.StartsWith("TOOL-")) return sku.Contains("BOSCH") ? supToolsBosch : supTools;
                if (sku.StartsWith("ELEC-")) return sku.Contains("PHILIPS") ? supPhilips : supElectric;
                if (sku.StartsWith("NET-")) return supNetwork;
                if (sku.StartsWith("SEC-")) return supSecurity;
                if (sku.StartsWith("FUR-")) return supFurniture;
                if (sku.StartsWith("FOOD-")) return supFood;
                if (sku.StartsWith("STA-")) return supStationery;
                return supTech;
            }

            // Helper số lượng nhập kho ban đầu
            int GetInitialImportQty(string sku)
            {
                // Cố ý để 2 mặt hàng hết sạch tồn kho (Out of Stock = 0)
                if (sku == "AUD-DALTON-15G") return 2;    // Đã bán 2 -> Còn 0 (Hết hàng!)
                if (sku == "KIT-VITAMIX-E310") return 2;   // Đã bán 2 -> Còn 0 (Hết hàng!)

                // Cố ý để một vài mặt hàng có tồn kho thấp để kích hoạt cảnh báo Low Stock
                if (sku == "AUD-JBL-CHG5") return 8;      // Đã bán 6 -> Còn 2 (Mức min: 5) => Cảnh báo tồn thấp
                if (sku == "HOME-DYSON-HP09") return 3;   // Đã bán 1 -> Còn 2 (Mức min: 4) => Cảnh báo tồn thấp
                if (sku == "TECH-MAC-M3") return 5;       // Đã bán 3 -> Còn 2 (Mức min: 4) => Cảnh báo tồn thấp
                if (sku == "SEC-HIK-4K") return 12;       // Đã bán 10 -> Còn 2 (Mức min: 6) => Cảnh báo tồn thấp
                if (sku == "TOOL-MAKITA-DHP") return 7;   // Đã bán 5 -> Còn 2 (Mức min: 5) => Cảnh báo tồn thấp

                if (sku.StartsWith("MAT-XMHATIEN")) return 600;
                if (sku.StartsWith("MAT-")) return 120;
                if (sku.StartsWith("ELEC-RANGDONG") || sku.StartsWith("ELEC-BINHMINH")) return 300;
                if (sku.StartsWith("ELEC-CADIVI")) return 40;
                if (sku.StartsWith("ELEC-")) return 80;
                if (sku.StartsWith("STA-DOUBLEA") || sku.StartsWith("STA-TLONG")) return 150;
                if (sku.StartsWith("STA-")) return 100;
                if (sku.StartsWith("FOOD-")) return 80;
                if (sku.StartsWith("FUR-PLASTIC")) return 120;
                if (sku.StartsWith("FUR-")) return 25;
                if (sku.StartsWith("TOOL-")) return 40;
                if (sku.StartsWith("SEC-")) return 35;
                if (sku.StartsWith("NET-AMP") || sku.StartsWith("NET-RJ45")) return 80;
                if (sku.StartsWith("NET-")) return 30;
                if (sku.StartsWith("KIT-")) return 25;
                if (sku.StartsWith("HOME-")) return 20;
                if (sku.StartsWith("AUD-")) return 30;
                if (sku.StartsWith("TECH-IP") || sku.StartsWith("TECH-MAC")) return 25;
                return 40;
            }

            // 1. NHẬP KHO BAN ĐẦU CHO TẤT CẢ SẢN PHẨM (Khớp với ngày nhập/ngày tạo)
            foreach (var p in products)
            {
                var sup = GetSupplierForSku(p.Sku);
                int qty = GetInitialImportQty(p.Sku);

                transactions.Add(new InventoryTransaction
                {
                    ProductId = p.Id,
                    SupplierId = sup.Id,
                    Type = "IN",
                    Quantity = qty,
                    TransactionDate = p.CreatedAt,
                    ReferenceId = null,
                    CreatedByName = "Nguyễn Văn Kho (Thủ kho)",
                    Note = $"Nhập kho ban đầu - Sản phẩm {p.Name} từ {sup.Name}"
                });

                p.StockQuantity += qty;
            }

            // 2. NHẬP BỔ SUNG ĐỢT 2 CHO MẶT HÀNG BÁN CHẠY (12 ngày trước)
            var restockSkus = new[]
            {
                ("MAT-XMHATIEN-50K", 300),
                ("MAT-DULUX-5L", 50),
                ("TECH-IP15PM", 15),
                ("TECH-LOGI-MX3S", 25),
                ("AUD-AIRPODS-P2", 20),
                ("STA-DOUBLEA-70G", 80),
                ("ELEC-RANGDONG-20W", 150)
            };
            foreach (var (sku, addQty) in restockSkus)
            {
                if (pDict.TryGetValue(sku, out var p))
                {
                    var sup = GetSupplierForSku(sku);
                    transactions.Add(new InventoryTransaction
                    {
                        ProductId = p.Id,
                        SupplierId = sup.Id,
                        Type = "IN",
                        Quantity = addQty,
                        TransactionDate = now.AddDays(-12),
                        ReferenceId = null,
                        CreatedByName = "Nguyễn Văn Kho (Thủ kho)",
                        Note = $"Nhập bổ sung đợt 2 theo nhu cầu dự án - Sản phẩm {p.Name}"
                    });
                    p.StockQuantity += addQty;
                }
            }

            // 3. TẠO 70+ ĐƠN HÀNG TRẢI DÀI TRONG 30 NGÀY
            var staffList = new[]
            {
                "Lê Thị Lan (Kinh doanh)",
                "Trần Ngọc Trí",
                "Trần Minh Quân (Kinh doanh 2)",
                "Quản trị viên hệ thống"
            };

            var orders = new List<Order>();

            // Định nghĩa danh sách các đơn hàng chi tiết
            var orderConfigs = new List<(int custIdx, int daysAgo, int hoursAgo, string status, (string sku, int qty)[] items)>
            {
                // ===== HÔM NAY (0 ngày trước) - 6 đơn =====
                (0, 0, 1, "COMPLETED", new[] { ("TECH-IP15PM", 1), ("TECH-LOGI-MX3S", 1) }),
                (1, 0, 2, "COMPLETED", new[] { ("AUD-AIRPODS-P2", 2), ("AUD-BOSE-FLEX", 1) }),
                (2, 0, 3, "COMPLETED", new[] { ("MAT-XMHATIEN-50K", 100), ("MAT-DULUX-5L", 15), ("MAT-WEBER-FIX", 20) }),
                (5, 0, 4, "PROCESSING", new[] { ("HOME-ECOVACS-T20", 1), ("KIT-PHILIPS-AF", 1) }),
                (6, 0, 5, "PENDING", new[] { ("ELEC-CADIVI-2X25", 5), ("ELEC-PANASONIC-CB", 10) }),
                (11, 0, 6, "COMPLETED", new[] { ("FOOD-COFFEE-1KG", 3), ("FOOD-TEA-OOLONG", 2), ("STA-NOTEBOOK-A5", 2) }),

                // ===== HÔM QUA (1 ngày trước) - 5 đơn =====
                (4, 1, 3, "COMPLETED", new[] { ("TECH-DELL-U27", 3), ("TECH-LOGI-MX3S", 5), ("TECH-KEYCHRON-Q1", 2) }),
                (7, 1, 5, "COMPLETED", new[] { ("KIT-BOSCH-PPI", 1), ("KIT-DELONGHI-EC", 1) }),
                (8, 1, 8, "COMPLETED", new[] { ("MAT-KOVA-CT11A", 8), ("MAT-DULUX-18L", 4), ("MAT-JOTUN-PUTTY", 10) }),
                (14, 1, 10, "COMPLETED", new[] { ("STA-DOUBLEA-70G", 25), ("STA-KINGJIM-7CM", 30), ("STA-TLONG-PEN20", 10) }),
                (3, 1, 12, "SHIPPED", new[] { ("AUD-JBL-CHG5", 4), ("AUD-SONY-1000XM5", 2) }),

                // ===== 2 NGÀY TRƯỚC - 5 đơn =====
                (9, 2, 2, "COMPLETED", new[] { ("NET-ASUS-AX58U", 4), ("NET-AMP-CAT6", 3), ("NET-RUIJIE-POE", 2) }),
                (12, 2, 4, "COMPLETED", new[] { ("TOOL-MAKITA-DHP", 3), ("TOOL-BOSCH-GSR", 4), ("TOOL-STANLEY-BOX", 3) }),
                (15, 2, 7, "COMPLETED", new[] { ("FUR-SIHOO-M57", 4), ("FUR-DESK-MOTOR", 2) }),
                (10, 2, 9, "COMPLETED", new[] { ("FOOD-CASHEW-SALT", 10), ("FOOD-HONEY-1L", 5), ("FOOD-MILK-NUT12", 4) }),
                (13, 2, 11, "PENDING", new[] { ("SEC-HIK-4K", 6), ("SEC-HIK-NVR8", 1), ("SEC-WD-PURPLE4T", 2) }),

                // ===== 3 NGÀY TRƯỚC - 4 đơn =====
                (2, 3, 3, "COMPLETED", new[] { ("MAT-HOAPHAT-D10", 10), ("MAT-DONGTAM-60", 25), ("MAT-SIKA-LATEX", 12) }),
                (6, 3, 5, "COMPLETED", new[] { ("ELEC-SOLAR-200W", 4), ("ELEC-DUHAL-PANEL", 8), ("ELEC-SCHNEIDER-SW", 15) }),
                (16, 3, 8, "CANCELLED", new[] { ("HOME-DYSON-HP09", 1) }),
                (17, 3, 10, "COMPLETED", new[] { ("KIT-ZOJIRUSHI-18", 1), ("KIT-HUROM-H200", 1) }),

                // ===== 4 NGÀY TRƯỚC - 4 đơn =====
                (4, 4, 2, "COMPLETED", new[] { ("TECH-MAC-M3", 2), ("TECH-IPAD-AIR", 2), ("TECH-ANKER-HUB", 4) }),
                (18, 4, 4, "COMPLETED", new[] { ("AUD-MARSHALL-ST3", 1), ("AUD-SENN-HD600", 1), ("KIT-VITAMIX-E310", 2) }),
                (19, 4, 7, "COMPLETED", new[] { ("HOME-SHARP-D20A", 2), ("HOME-PHILIPS-GC", 2) }),
                (20, 4, 9, "COMPLETED", new[] { ("FOOD-COFFEE-1KG", 15), ("FOOD-MILK-NUT12", 8) }),

                // ===== 5 NGÀY TRƯỚC - 4 đơn =====
                (21, 5, 3, "COMPLETED", new[] { ("SEC-KAADAS-K9", 2), ("SEC-EZVIZ-DB2", 2) }),
                (22, 5, 5, "COMPLETED", new[] { ("FUR-RACK-4TIER", 4), ("FUR-TROLLEY-150", 2) }),
                (23, 5, 8, "COMPLETED", new[] { ("STA-CASIO-580VN", 5), ("STA-DELI-SHEET", 10) }),
                (8, 5, 11, "COMPLETED", new[] { ("MAT-XMHATIEN-50K", 150), ("MAT-WEBER-FIX", 30) }),

                // ===== 6 NGÀY TRƯỚC - 4 đơn =====
                (0, 6, 2, "COMPLETED", new[] { ("HOME-DYSON-HP09", 1), ("HOME-DYSON-HD08", 1) }),
                (1, 6, 4, "COMPLETED", new[] { ("AUD-SHURE-SM7B", 1), ("AUD-HYPERX-C3", 2) }),
                (5, 6, 6, "COMPLETED", new[] { ("KIT-BOSCH-SMS4", 1), ("KIT-ELMICH-5SET", 2) }),
                (24, 6, 9, "SHIPPED", new[] { ("NET-DRAYTEK-2926", 2), ("NET-AMP-CAT6", 4) }),

                // ===== 7-10 NGÀY TRƯỚC - 10 đơn =====
                (25, 7, 2, "COMPLETED", new[] { ("FUR-LOCKER-6DOOR", 2), ("FUR-CHAIR-OFFICE", 6) }),
                (26, 7, 5, "COMPLETED", new[] { ("ELEC-RANGDONG-20W", 50), ("ELEC-PANASONIC-CB", 12) }),
                (27, 8, 3, "COMPLETED", new[] { ("AUD-DALTON-15G", 2), ("AUD-SAMSUNG-Q990", 1) }),
                (28, 8, 6, "COMPLETED", new[] { ("ELEC-KINGLED-12W", 10), ("ELEC-DUHAL-PANEL", 6) }),
                (29, 9, 2, "COMPLETED", new[] { ("TECH-SSD-990PRO", 4), ("TECH-RAM-FURY32", 4) }),
                (30, 9, 5, "COMPLETED", new[] { ("SEC-DAHUA-2MP", 8), ("SEC-CABLE-RG59", 4), ("SEC-POWER-12V10", 3) }),
                (31, 9, 8, "COMPLETED", new[] { ("HOME-XIAOMI-TOW", 4), ("HOME-COWAY-1009", 2) }),
                (32, 10, 3, "COMPLETED", new[] { ("FOOD-GRANOLA-500", 15), ("FOOD-MAROU-85", 20) }),
                (33, 10, 6, "COMPLETED", new[] { ("TOOL-TOTAL-HEX", 8), ("TOOL-TAJIMA-75M", 10) }),
                (34, 10, 9, "CANCELLED", new[] { ("TECH-ASUS-240HZ", 1) }),

                // ===== 11-18 NGÀY TRƯỚC - 14 đơn =====
                (2, 11, 4, "COMPLETED", new[] { ("MAT-XMHATIEN-50K", 120), ("MAT-HOAPHAT-D10", 8) }),
                (4, 12, 3, "COMPLETED", new[] { ("TECH-IP15PM", 2), ("TECH-MAC-M3", 1) }),
                (7, 12, 7, "COMPLETED", new[] { ("ELEC-CADIVI-2X25", 8), ("ELEC-BINHMINH-27", 20) }),
                (9, 13, 2, "COMPLETED", new[] { ("NET-TPLINK-EAP", 4), ("NET-RJ45-GOLD", 5) }),
                (12, 13, 6, "COMPLETED", new[] { ("TOOL-MAKITA-9553", 4), ("TOOL-BOSCH-DRILL", 6) }),
                (14, 14, 3, "COMPLETED", new[] { ("STA-HP-TONER85A", 3), ("STA-DOUBLEA-70G", 20) }),
                (15, 14, 8, "COMPLETED", new[] { ("FUR-MEETING-24", 1), ("FUR-CHAIR-OFFICE", 8) }),
                (20, 15, 4, "COMPLETED", new[] { ("FOOD-COFFEE-1KG", 10), ("FOOD-TEA-OOLONG", 5) }),
                (3, 15, 9, "COMPLETED", new[] { ("AUD-AIRPODS-P2", 3), ("AUD-JBL-CHG5", 2) }),
                (6, 16, 3, "COMPLETED", new[] { ("TOOL-YQK-300", 2), ("TOOL-SCREW-BOX", 10) }),
                (8, 16, 7, "COMPLETED", new[] { ("MAT-DULUX-5L", 20), ("MAT-KOVA-CT11A", 5) }),
                (10, 17, 4, "COMPLETED", new[] { ("FOOD-MONSTER-24", 8), ("FOOD-JUICE-APPLE", 12) }),
                (21, 17, 8, "COMPLETED", new[] { ("SEC-TUYA-ALARM", 2), ("SEC-SMOKE-ZIG", 6) }),
                (25, 18, 5, "COMPLETED", new[] { ("FUR-PLASTIC-BIN", 40), ("FUR-PALLET-HEAVY", 2) }),

                // ===== 19-30 NGÀY TRƯỚC - 16 đơn =====
                (2, 19, 3, "COMPLETED", new[] { ("MAT-XMHATIEN-50K", 100), ("MAT-WEBER-FIX", 25) }),
                (4, 20, 4, "COMPLETED", new[] { ("TECH-DELL-U27", 2), ("TECH-LOGI-MX3S", 4) }),
                (1, 21, 2, "COMPLETED", new[] { ("AUD-SONY-1000XM5", 1) }),
                (7, 22, 5, "COMPLETED", new[] { ("ELEC-RANGDONG-20W", 40), ("ELEC-MIHA-VALVE", 15) }),
                (9, 23, 3, "COMPLETED", new[] { ("NET-AMP-CAT6", 2), ("NET-RACK-6U", 2) }),
                (12, 24, 6, "COMPLETED", new[] { ("TOOL-DEWALT-SAW", 2), ("TOOL-MAKITA-DHP", 2) }),
                (14, 25, 2, "COMPLETED", new[] { ("STA-POSTIT-3M", 20), ("STA-TAPE-CLEAR6", 8) }),
                (16, 26, 4, "COMPLETED", new[] { ("KIT-INSTANT-6L", 2), ("KIT-TOSHIBA-24L", 2) }),
                (20, 27, 3, "COMPLETED", new[] { ("FOOD-BIRDNEST-50", 2), ("FOOD-HONEY-1L", 4) }),
                (22, 28, 5, "COMPLETED", new[] { ("FUR-SIHOO-M57", 2), ("FUR-LAMP-LEDDESK", 4) }),
                (24, 29, 2, "COMPLETED", new[] { ("NET-ASUS-AX58U", 2), ("NET-UGREEN-3M", 10) }),
                (26, 29, 7, "COMPLETED", new[] { ("ELEC-NANO-TAPE", 10), ("ELEC-SCHNEIDER-SW", 12) }),
                (28, 30, 3, "COMPLETED", new[] { ("AUD-MARSHALL-ST3", 1) }),
                (30, 30, 6, "COMPLETED", new[] { ("SEC-HIK-4K", 4), ("SEC-WD-PURPLE4T", 2) }),
                (32, 30, 8, "COMPLETED", new[] { ("FOOD-CASHEW-SALT", 8), ("FOOD-MAROU-85", 10) }),
                (11, 30, 10, "CANCELLED", new[] { ("TECH-IPAD-AIR", 1) })
            };

            for (int i = 0; i < orderConfigs.Count; i++)
            {
                var cfg = orderConfigs[i];
                var cust = customers[cfg.custIdx % customers.Count];
                var orderDate = now.AddDays(-cfg.daysAgo).AddHours(-cfg.hoursAgo);

                var order = new Order
                {
                    CustomerId = cust.Id,
                    OrderDate = orderDate,
                    Status = cfg.status,
                    ShippingAddress = cust.Address,
                    CreatedByName = staffList[i % staffList.Length],
                    OrderItems = new List<OrderItem>()
                };

                double total = 0;
                foreach (var item in cfg.items)
                {
                    if (pDict.TryGetValue(item.sku, out var p))
                    {
                        order.OrderItems.Add(new OrderItem
                        {
                            ProductId = p.Id,
                            Quantity = item.qty,
                            Price = p.Price,
                            CostPrice = p.CostPrice > 0 ? p.CostPrice : Math.Round(p.Price * 0.76)
                        });
                        total += p.Price * item.qty;
                    }
                }

                order.TotalAmount = total;

                // Thiết lập số tiền thanh toán (PaidAmount)
                if (cfg.status == "CANCELLED")
                {
                    order.PaidAmount = 0;
                }
                else if (cfg.status == "PENDING" || cfg.status == "PROCESSING")
                {
                    // Đặt cọc 30%
                    order.PaidAmount = Math.Round((total * 0.3) / 1000.0) * 1000.0;
                }
                else if (cfg.custIdx == 2 || cfg.custIdx == 8 || cfg.custIdx == 9 || cfg.custIdx == 14)
                {
                    // Các dự án lớn / nhà thầu xây dựng / doanh nghiệp: thanh toán 60% còn lại công nợ
                    order.PaidAmount = Math.Round((total * 0.6) / 1000.0) * 1000.0;
                }
                else
                {
                    // Các đơn hàng còn lại đã thanh toán đủ 100%
                    order.PaidAmount = total;
                }

                orders.Add(order);
            }

            context.Orders.AddRange(orders);
            context.SaveChanges();

            // 4. TỰ ĐỘNG TẠO PHIẾU XUẤT KHO (OUT) CHO CÁC ĐƠN ĐÃ XUẤT (COMPLETED & SHIPPED)
            var shippedOrders = orders.Where(o => o.Status == "COMPLETED" || o.Status == "SHIPPED").ToList();
            foreach (var o in shippedOrders)
            {
                var custName = customers.FirstOrDefault(c => c.Id == o.CustomerId)?.Name ?? "Khách hàng";

                foreach (var item in o.OrderItems)
                {
                    transactions.Add(new InventoryTransaction
                    {
                        ProductId = item.ProductId,
                        Type = "OUT",
                        Quantity = item.Quantity,
                        TransactionDate = o.OrderDate,
                        ReferenceId = o.Id,
                        SupplierId = null,
                        CreatedByName = o.CreatedByName ?? "Lê Thị Lan (Kinh doanh)",
                        Note = $"Xuất kho bán hàng - Đơn hàng #{o.Id} (Khách: {custName})"
                    });

                    // Khấu trừ tồn kho thực tế
                    var prod = products.FirstOrDefault(p => p.Id == item.ProductId);
                    if (prod != null)
                    {
                        prod.StockQuantity -= item.Quantity;
                    }
                }
            }

            // 5. TẠO 8 PHIẾU KIỂM KÊ ĐIỀU CHỈNH (ADJUST) THỰC TẾ
            var adjustments = new List<(string sku, int diffQty, int daysAgo, string note)>
            {
                ("MAT-XMHATIEN-50K", -10, 3, "Biên bản kiểm kê định kỳ kho #KK-01 - Hao hụt rách bao bì khi bốc xếp"),
                ("TECH-LOGI-MX3S", 2, 4, "Biên bản kiểm kê #KK-02 - Thừa thực tế chuột bảo hành đối chiếu hãng"),
                ("ELEC-RANGDONG-20W", -4, 5, "Biên bản kiểm kê #KK-03 - Bể vỡ bóng đèn trong quá trình vận chuyển"),
                ("NET-AMP-CAT6", 1, 7, "Biên bản kiểm kê #KK-04 - Thừa thực tế 1 thùng cáp mạng đối chiếu kiểm đếm"),
                ("TECH-DELL-U27", -1, 9, "Biên bản kiểm kê #KK-05 - Đổi trả hàng bảo hành màn hình lỗi điểm chết"),
                ("MAT-DULUX-5L", -2, 11, "Biên bản #KK-06 - Xuất mẫu thử nghiệm cho nhà thầu Hòa Bình kiểm định"),
                ("STA-DOUBLEA-70G", 5, 14, "Biên bản #KK-07 - Nhà cung cấp giao bù 5 thùng giấy in đợt khuyến mãi"),
                ("FOOD-BIRDNEST-50", -1, 16, "Biên bản #KK-08 - Hỏng hộp quà yến sào do rơi rớt khi sắp xếp kệ")
            };

            foreach (var adj in adjustments)
            {
                if (pDict.TryGetValue(adj.sku, out var p))
                {
                    transactions.Add(new InventoryTransaction
                    {
                        ProductId = p.Id,
                        Type = "ADJUST",
                        Quantity = adj.diffQty,
                        TransactionDate = now.AddDays(-adj.daysAgo),
                        ReferenceId = null,
                        SupplierId = null,
                        CreatedByName = "Nguyễn Văn Kho (Thủ kho)",
                        Note = adj.note
                    });

                    p.StockQuantity += adj.diffQty;
                }
            }

            context.InventoryTransactions.AddRange(transactions);

            // 6. ĐỒNG BỘ DOANH SỐ TÍCH LŨY CỦA KHÁCH HÀNG (TotalPurchased)
            foreach (var cust in customers)
            {
                var successfulOrders = orders
                    .Where(o => o.CustomerId == cust.Id && (o.Status == "COMPLETED" || o.Status == "SHIPPED"));
                cust.TotalPurchased = successfulOrders.Sum(o => o.TotalAmount);
            }

            context.SaveChanges();
        }
    }
}
