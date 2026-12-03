using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace KhoBackend.Data
{
    public static class SchemaUpgradeHelper
    {
        public static async Task EnsureAdvancedColumnsAsync(AppDbContext context, ILogger? logger = null)
        {
            const string sql = @"
                IF COL_LENGTH('Products', 'CostPrice') IS NULL
                    ALTER TABLE Products ADD CostPrice decimal(18,2) NOT NULL DEFAULT 0;

                IF COL_LENGTH('Products', 'ManufacturingDate') IS NULL
                    ALTER TABLE Products ADD ManufacturingDate datetime2 NULL;

                IF COL_LENGTH('Products', 'ExpiryDate') IS NULL
                    ALTER TABLE Products ADD ExpiryDate datetime2 NULL;

                IF NOT EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE object_id = OBJECT_ID(N'dbo.Products') AND name = N'RowVersion'
                )
                BEGIN
                    ALTER TABLE [Products] ADD [RowVersion] rowversion NULL;
                END

                IF NOT EXISTS (
                    SELECT 1 FROM sys.check_constraints
                    WHERE name = N'CK_Products_Stock_NonNegative' AND parent_object_id = OBJECT_ID(N'dbo.Products')
                )
                AND NOT EXISTS (SELECT 1 FROM [Products] WHERE [StockQuantity] < 0)
                BEGIN
                    ALTER TABLE [Products] WITH CHECK ADD CONSTRAINT [CK_Products_Stock_NonNegative] CHECK ([StockQuantity] >= 0);
                END

                IF NOT EXISTS (
                    SELECT 1 FROM sys.check_constraints
                    WHERE name = N'CK_OrderItems_Quantity_Positive' AND parent_object_id = OBJECT_ID(N'dbo.OrderItems')
                )
                AND NOT EXISTS (SELECT 1 FROM [OrderItems] WHERE [Quantity] <= 0)
                BEGIN
                    ALTER TABLE [OrderItems] WITH CHECK ADD CONSTRAINT [CK_OrderItems_Quantity_Positive] CHECK ([Quantity] > 0);
                END

                IF NOT EXISTS (
                    SELECT 1 FROM sys.check_constraints
                    WHERE name = N'CK_InventoryTransactions_Quantity_Valid' AND parent_object_id = OBJECT_ID(N'dbo.InventoryTransactions')
                )
                AND NOT EXISTS (SELECT 1 FROM [InventoryTransactions] WHERE [Quantity] = 0 OR ([Type] <> N'ADJUST' AND [Quantity] < 0))
                BEGIN
                    ALTER TABLE [InventoryTransactions] WITH CHECK ADD CONSTRAINT [CK_InventoryTransactions_Quantity_Valid] CHECK (([Type] = N'ADJUST' AND [Quantity] <> 0) OR ([Type] <> N'ADJUST' AND [Quantity] > 0));
                END

                IF EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE object_id = OBJECT_ID(N'dbo.Orders') AND name = N'Status' AND max_length = -1
                )
                BEGIN
                    ALTER TABLE [Orders] ALTER COLUMN [Status] nvarchar(32) NOT NULL;
                END

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Orders_OrderDate_Status' AND object_id = OBJECT_ID(N'dbo.Orders'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Orders_OrderDate_Status]
                    ON [Orders] ([OrderDate], [Status])
                    INCLUDE ([TotalAmount], [PaidAmount], [CustomerId]);
                END

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Orders_Status_OrderDate' AND object_id = OBJECT_ID(N'dbo.Orders'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Orders_Status_OrderDate]
                    ON [Orders] ([Status], [OrderDate])
                    INCLUDE ([TotalAmount], [PaidAmount]);
                END

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Products_StockQuantity_MinStockLevel' AND object_id = OBJECT_ID(N'dbo.Products'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Products_StockQuantity_MinStockLevel]
                    ON [Products] ([StockQuantity], [MinStockLevel])
                    INCLUDE ([Price], [CostPrice], [ExpiryDate]);
                END

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Products_ExpiryDate' AND object_id = OBJECT_ID(N'dbo.Products'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Products_ExpiryDate]
                    ON [Products] ([ExpiryDate])
                    INCLUDE ([StockQuantity], [MinStockLevel]);
                END

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Products_CategoryId_StockQuantity' AND object_id = OBJECT_ID(N'dbo.Products'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Products_CategoryId_StockQuantity]
                    ON [Products] ([CategoryId], [StockQuantity])
                    INCLUDE ([CostPrice]);
                END

                IF EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE object_id = OBJECT_ID(N'dbo.Products') AND name = N'Sku' AND max_length = -1
                )
                BEGIN
                    ALTER TABLE [Products] ALTER COLUMN [Sku] nvarchar(100) NOT NULL;
                END

                IF EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE object_id = OBJECT_ID(N'dbo.Products') AND name = N'Name' AND max_length = -1
                )
                BEGIN
                    ALTER TABLE [Products] ALTER COLUMN [Name] nvarchar(300) NOT NULL;
                END

                IF EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE object_id = OBJECT_ID(N'dbo.InventoryVouchers') AND name = N'Type' AND max_length = -1
                )
                BEGIN
                    ALTER TABLE [InventoryVouchers] ALTER COLUMN [Type] nvarchar(20) NOT NULL;
                END

                IF EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE object_id = OBJECT_ID(N'dbo.InventoryTransactions') AND name = N'Type' AND max_length = -1
                )
                BEGIN
                    ALTER TABLE [InventoryTransactions] ALTER COLUMN [Type] nvarchar(20) NOT NULL;
                END

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Products_Sku' AND object_id = OBJECT_ID(N'dbo.Products'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Products_Sku] ON [Products] ([Sku]);
                END

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Products_Name' AND object_id = OBJECT_ID(N'dbo.Products'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Products_Name] ON [Products] ([Name]);
                END

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Products_CreatedAt' AND object_id = OBJECT_ID(N'dbo.Products'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Products_CreatedAt] ON [Products] ([CreatedAt]);
                END

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_InventoryVouchers_VoucherDate_Type' AND object_id = OBJECT_ID(N'dbo.InventoryVouchers'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_InventoryVouchers_VoucherDate_Type]
                    ON [InventoryVouchers] ([VoucherDate], [Type])
                    INCLUDE ([TotalAmount], [TotalQuantity], [VoucherNumber]);
                END

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_InventoryTransactions_TransactionDate_Type' AND object_id = OBJECT_ID(N'dbo.InventoryTransactions'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_InventoryTransactions_TransactionDate_Type]
                    ON [InventoryTransactions] ([TransactionDate], [Type]);
                END

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_CreatedAt' AND object_id = OBJECT_ID(N'dbo.AuditLogs'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_AuditLogs_CreatedAt]
                    ON [AuditLogs] ([CreatedAt])
                    INCLUDE ([Action], [ActorEmail]);
                END

                IF COL_LENGTH('Orders', 'PaidAmount') IS NULL
                    ALTER TABLE Orders ADD PaidAmount decimal(18,2) NOT NULL DEFAULT 0;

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
                    ALTER TABLE OrderItems ADD CostPrice decimal(18,2) NOT NULL DEFAULT 0;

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
                        TotalAmount decimal(18,2) NOT NULL DEFAULT 0,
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
                    ALTER TABLE InventoryTransactions ADD UnitPrice decimal(18,2) NOT NULL DEFAULT 0;

                IF COL_LENGTH('InventoryTransactions', 'LineTotal') IS NULL
                    ALTER TABLE InventoryTransactions ADD LineTotal decimal(18,2) NOT NULL DEFAULT 0;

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

                IF COL_LENGTH('Users', 'IsActive') IS NULL
                    ALTER TABLE [Users] ADD [IsActive] bit NOT NULL DEFAULT 1;

                IF COL_LENGTH('Users', 'FailedLoginCount') IS NULL
                    ALTER TABLE [Users] ADD [FailedLoginCount] int NOT NULL DEFAULT 0;

                IF COL_LENGTH('Users', 'LockoutEndUtc') IS NULL
                    ALTER TABLE [Users] ADD [LockoutEndUtc] datetime2 NULL;

                IF COL_LENGTH('Users', 'TokenVersion') IS NULL
                    ALTER TABLE [Users] ADD [TokenVersion] int NOT NULL DEFAULT 1;

                IF COL_LENGTH('Orders', 'HoldExpiresAt') IS NULL
                    ALTER TABLE [Orders] ADD [HoldExpiresAt] datetime2 NULL;

                IF COL_LENGTH('InventoryTransactions', 'ReferenceType') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD [ReferenceType] nvarchar(32) NULL;

                IF OBJECT_ID('OrderPayments', 'U') IS NULL
                BEGIN
                    CREATE TABLE [OrderPayments] (
                        [Id] int IDENTITY(1,1) NOT NULL PRIMARY KEY,
                        [OrderId] int NOT NULL,
                        [Amount] decimal(18,2) NOT NULL,
                        [PaymentMethod] nvarchar(32) NOT NULL DEFAULT N'Cash',
                        [ReferenceCode] nvarchar(100) NULL,
                        [Note] nvarchar(500) NULL,
                        [CollectedByUserId] int NULL,
                        [CollectedByUsername] nvarchar(150) NOT NULL DEFAULT N'',
                        [CreatedAt] datetime2 NOT NULL DEFAULT GETUTCDATE(),
                        CONSTRAINT [CK_OrderPayments_Amount_NonZero] CHECK ([Amount] <> 0),
                        CONSTRAINT [FK_OrderPayments_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders]([Id]) ON DELETE CASCADE
                    );
                    CREATE INDEX [IX_OrderPayments_OrderId_CreatedAt] ON [OrderPayments] ([OrderId], [CreatedAt]);

                    INSERT INTO [OrderPayments] ([OrderId], [Amount], [PaymentMethod], [ReferenceCode], [Note], [CollectedByUserId], [CollectedByUsername], [CreatedAt])
                    SELECT
                        o.[Id],
                        o.[PaidAmount],
                        N'Cash',
                        NULL,
                        N'Kết chuyển số dư thanh toán lịch sử khi khởi tạo sổ cái',
                        NULL,
                        LEFT(COALESCE(NULLIF(LTRIM(RTRIM(o.[CreatedByName])), N''), N'Hệ thống'), 150),
                        o.[OrderDate]
                    FROM [Orders] o
                    WHERE o.[PaidAmount] > 0
                      AND NOT EXISTS (SELECT 1 FROM [OrderPayments] op WHERE op.[OrderId] = o.[Id]);
                END
            ";

            await context.Database.ExecuteSqlRawAsync(sql);

            // Kiểm tra và ghi cảnh báo nếu có dữ liệu nghiệp vụ bất thường (tuyệt đối không tự ý sửa ngầm)
            var invalidProducts = await context.Products.AsNoTracking().CountAsync(p => p.StockQuantity < 0);
            if (invalidProducts > 0)
            {
                var msg = $"[SchemaUpgradeHelper] Cảnh báo: Phát hiện {invalidProducts} sản phẩm có StockQuantity < 0. Không tự động ghi đè dữ liệu; vui lòng kiểm kê và xử lý thủ công.";
                logger?.LogWarning(msg);
                if (logger == null) Console.WriteLine(msg);
            }

            var invalidOrderItems = await context.OrderItems.AsNoTracking().CountAsync(oi => oi.Quantity <= 0);
            if (invalidOrderItems > 0)
            {
                var msg = $"[SchemaUpgradeHelper] Cảnh báo: Phát hiện {invalidOrderItems} dòng đơn hàng có Quantity <= 0. Không tự động ghi đè dữ liệu.";
                logger?.LogWarning(msg);
                if (logger == null) Console.WriteLine(msg);
            }

            var invalidTx = await context.InventoryTransactions.AsNoTracking()
                .CountAsync(t => t.Quantity == 0 || (t.Type != "ADJUST" && t.Quantity < 0));
            if (invalidTx > 0)
            {
                var msg = $"[SchemaUpgradeHelper] Cảnh báo: Phát hiện {invalidTx} giao dịch kho có Quantity bất thường. Không tự động ghi đè dữ liệu.";
                logger?.LogWarning(msg);
                if (logger == null) Console.WriteLine(msg);
            }
        }
    }
}
