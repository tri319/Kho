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
            ";

            await context.Database.ExecuteSqlRawAsync(sql);
        }
    }
}
