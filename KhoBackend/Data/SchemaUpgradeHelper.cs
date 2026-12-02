using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Data
{
    public static class SchemaUpgradeHelper
    {
        public static async Task EnsureAdvancedColumnsAsync(AppDbContext context)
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
                BEGIN
                    UPDATE [Products] SET [StockQuantity] = 0 WHERE [StockQuantity] < 0;
                    ALTER TABLE [Products] WITH CHECK ADD CONSTRAINT [CK_Products_Stock_NonNegative] CHECK ([StockQuantity] >= 0);
                END

                IF NOT EXISTS (
                    SELECT 1 FROM sys.check_constraints
                    WHERE name = N'CK_OrderItems_Quantity_Positive' AND parent_object_id = OBJECT_ID(N'dbo.OrderItems')
                )
                BEGIN
                    UPDATE [OrderItems] SET [Quantity] = 1 WHERE [Quantity] <= 0;
                    ALTER TABLE [OrderItems] WITH CHECK ADD CONSTRAINT [CK_OrderItems_Quantity_Positive] CHECK ([Quantity] > 0);
                END

                IF NOT EXISTS (
                    SELECT 1 FROM sys.check_constraints
                    WHERE name = N'CK_InventoryTransactions_Quantity_Valid' AND parent_object_id = OBJECT_ID(N'dbo.InventoryTransactions')
                )
                BEGIN
                    UPDATE [InventoryTransactions] SET [Quantity] = 1 WHERE [Quantity] = 0 OR ([Type] <> N'ADJUST' AND [Quantity] < 0);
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
            ";

            await context.Database.ExecuteSqlRawAsync(sql);
        }
    }
}
