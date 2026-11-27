using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KhoBackend.Migrations
{
    /// <inheritdoc />
    public partial class ConvertMoneyToDecimal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "Price",
                table: "Products",
                type: "decimal(18,2)",
                nullable: false,
                oldClrType: typeof(double),
                oldType: "float");

            migrationBuilder.AlterColumn<decimal>(
                name: "TotalAmount",
                table: "Orders",
                type: "decimal(18,2)",
                nullable: false,
                oldClrType: typeof(double),
                oldType: "float");

            migrationBuilder.AlterColumn<decimal>(
                name: "Price",
                table: "OrderItems",
                type: "decimal(18,2)",
                nullable: false,
                oldClrType: typeof(double),
                oldType: "float");

            migrationBuilder.AlterColumn<decimal>(
                name: "TotalPurchased",
                table: "Customers",
                type: "decimal(18,2)",
                nullable: false,
                oldClrType: typeof(double),
                oldType: "float");

            migrationBuilder.Sql(@"
                DECLARE @df nvarchar(128);

                -- Products
                IF COL_LENGTH('Products', 'CostPrice') IS NULL
                    ALTER TABLE [Products] ADD [CostPrice] decimal(18,2) NOT NULL CONSTRAINT [DF_Products_CostPrice] DEFAULT 0.0;
                ELSE IF EXISTS (SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id WHERE c.object_id = OBJECT_ID('Products') AND c.name = 'CostPrice' AND t.name = 'float')
                BEGIN
                    SELECT @df = d.name FROM sys.default_constraints d JOIN sys.columns c ON d.parent_object_id = c.object_id AND d.parent_column_id = c.column_id WHERE d.parent_object_id = OBJECT_ID('Products') AND c.name = 'CostPrice';
                    IF @df IS NOT NULL EXEC('ALTER TABLE [Products] DROP CONSTRAINT [' + @df + ']');
                    ALTER TABLE [Products] ALTER COLUMN [CostPrice] decimal(18,2) NOT NULL;
                    ALTER TABLE [Products] ADD CONSTRAINT [DF_Products_CostPrice] DEFAULT 0.0 FOR [CostPrice];
                END

                IF COL_LENGTH('Products', 'ExpiryDate') IS NULL
                    ALTER TABLE [Products] ADD [ExpiryDate] datetime2 NULL;
                IF COL_LENGTH('Products', 'ManufacturingDate') IS NULL
                    ALTER TABLE [Products] ADD [ManufacturingDate] datetime2 NULL;

                -- Orders
                IF COL_LENGTH('Orders', 'CreatedByName') IS NULL
                    ALTER TABLE [Orders] ADD [CreatedByName] nvarchar(max) NULL;
                IF COL_LENGTH('Orders', 'DeliveredAt') IS NULL
                    ALTER TABLE [Orders] ADD [DeliveredAt] datetime2 NULL;
                IF COL_LENGTH('Orders', 'DeliveredByName') IS NULL
                    ALTER TABLE [Orders] ADD [DeliveredByName] nvarchar(max) NULL;
                IF COL_LENGTH('Orders', 'DeliveryAccuracyMeters') IS NULL
                    ALTER TABLE [Orders] ADD [DeliveryAccuracyMeters] float NULL;
                IF COL_LENGTH('Orders', 'DeliveryAddressNote') IS NULL
                    ALTER TABLE [Orders] ADD [DeliveryAddressNote] nvarchar(max) NULL;
                IF COL_LENGTH('Orders', 'DeliveryLatitude') IS NULL
                    ALTER TABLE [Orders] ADD [DeliveryLatitude] float NULL;
                IF COL_LENGTH('Orders', 'DeliveryLongitude') IS NULL
                    ALTER TABLE [Orders] ADD [DeliveryLongitude] float NULL;
                IF COL_LENGTH('Orders', 'DeliveryProofImageUrl') IS NULL
                    ALTER TABLE [Orders] ADD [DeliveryProofImageUrl] nvarchar(max) NULL;
                IF COL_LENGTH('Orders', 'PaidAmount') IS NULL
                    ALTER TABLE [Orders] ADD [PaidAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_Orders_PaidAmount] DEFAULT 0.0;
                ELSE IF EXISTS (SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id WHERE c.object_id = OBJECT_ID('Orders') AND c.name = 'PaidAmount' AND t.name = 'float')
                BEGIN
                    SET @df = NULL;
                    SELECT @df = d.name FROM sys.default_constraints d JOIN sys.columns c ON d.parent_object_id = c.object_id AND d.parent_column_id = c.column_id WHERE d.parent_object_id = OBJECT_ID('Orders') AND c.name = 'PaidAmount';
                    IF @df IS NOT NULL EXEC('ALTER TABLE [Orders] DROP CONSTRAINT [' + @df + ']');
                    ALTER TABLE [Orders] ALTER COLUMN [PaidAmount] decimal(18,2) NOT NULL;
                    ALTER TABLE [Orders] ADD CONSTRAINT [DF_Orders_PaidAmount] DEFAULT 0.0 FOR [PaidAmount];
                END

                -- OrderItems
                IF COL_LENGTH('OrderItems', 'CostPrice') IS NULL
                    ALTER TABLE [OrderItems] ADD [CostPrice] decimal(18,2) NOT NULL CONSTRAINT [DF_OrderItems_CostPrice] DEFAULT 0.0;
                ELSE IF EXISTS (SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id WHERE c.object_id = OBJECT_ID('OrderItems') AND c.name = 'CostPrice' AND t.name = 'float')
                BEGIN
                    SET @df = NULL;
                    SELECT @df = d.name FROM sys.default_constraints d JOIN sys.columns c ON d.parent_object_id = c.object_id AND d.parent_column_id = c.column_id WHERE d.parent_object_id = OBJECT_ID('OrderItems') AND c.name = 'CostPrice';
                    IF @df IS NOT NULL EXEC('ALTER TABLE [OrderItems] DROP CONSTRAINT [' + @df + ']');
                    ALTER TABLE [OrderItems] ALTER COLUMN [CostPrice] decimal(18,2) NOT NULL;
                    ALTER TABLE [OrderItems] ADD CONSTRAINT [DF_OrderItems_CostPrice] DEFAULT 0.0 FOR [CostPrice];
                END

                -- InventoryTransactions
                IF COL_LENGTH('InventoryTransactions', 'AccountantName') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD [AccountantName] nvarchar(max) NULL;
                IF COL_LENGTH('InventoryTransactions', 'CreatedByName') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD [CreatedByName] nvarchar(max) NULL;
                IF COL_LENGTH('InventoryTransactions', 'DelivererName') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD [DelivererName] nvarchar(max) NULL;
                IF COL_LENGTH('InventoryTransactions', 'LineTotal') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD [LineTotal] decimal(18,2) NOT NULL CONSTRAINT [DF_InventoryTransactions_LineTotal] DEFAULT 0.0;
                ELSE IF EXISTS (SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id WHERE c.object_id = OBJECT_ID('InventoryTransactions') AND c.name = 'LineTotal' AND t.name = 'float')
                BEGIN
                    SET @df = NULL;
                    SELECT @df = d.name FROM sys.default_constraints d JOIN sys.columns c ON d.parent_object_id = c.object_id AND d.parent_column_id = c.column_id WHERE d.parent_object_id = OBJECT_ID('InventoryTransactions') AND c.name = 'LineTotal';
                    IF @df IS NOT NULL EXEC('ALTER TABLE [InventoryTransactions] DROP CONSTRAINT [' + @df + ']');
                    ALTER TABLE [InventoryTransactions] ALTER COLUMN [LineTotal] decimal(18,2) NOT NULL;
                    ALTER TABLE [InventoryTransactions] ADD CONSTRAINT [DF_InventoryTransactions_LineTotal] DEFAULT 0.0 FOR [LineTotal];
                END

                IF COL_LENGTH('InventoryTransactions', 'ManagerName') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD [ManagerName] nvarchar(max) NULL;
                IF COL_LENGTH('InventoryTransactions', 'PartnerName') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD [PartnerName] nvarchar(max) NULL;
                IF COL_LENGTH('InventoryTransactions', 'ReceiverName') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD [ReceiverName] nvarchar(max) NULL;
                IF COL_LENGTH('InventoryTransactions', 'Unit') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD [Unit] nvarchar(max) NULL;
                IF COL_LENGTH('InventoryTransactions', 'UnitPrice') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD [UnitPrice] decimal(18,2) NOT NULL CONSTRAINT [DF_InventoryTransactions_UnitPrice] DEFAULT 0.0;
                ELSE IF EXISTS (SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id WHERE c.object_id = OBJECT_ID('InventoryTransactions') AND c.name = 'UnitPrice' AND t.name = 'float')
                BEGIN
                    SET @df = NULL;
                    SELECT @df = d.name FROM sys.default_constraints d JOIN sys.columns c ON d.parent_object_id = c.object_id AND d.parent_column_id = c.column_id WHERE d.parent_object_id = OBJECT_ID('InventoryTransactions') AND c.name = 'UnitPrice';
                    IF @df IS NOT NULL EXEC('ALTER TABLE [InventoryTransactions] DROP CONSTRAINT [' + @df + ']');
                    ALTER TABLE [InventoryTransactions] ALTER COLUMN [UnitPrice] decimal(18,2) NOT NULL;
                    ALTER TABLE [InventoryTransactions] ADD CONSTRAINT [DF_InventoryTransactions_UnitPrice] DEFAULT 0.0 FOR [UnitPrice];
                END

                IF COL_LENGTH('InventoryTransactions', 'VoucherId') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD [VoucherId] int NULL;
                IF COL_LENGTH('InventoryTransactions', 'VoucherNumber') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD [VoucherNumber] nvarchar(max) NULL;
                IF COL_LENGTH('InventoryTransactions', 'WarehouseKeeperName') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD [WarehouseKeeperName] nvarchar(max) NULL;
                IF COL_LENGTH('InventoryTransactions', 'WarehouseName') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD [WarehouseName] nvarchar(max) NULL;

                -- AiApiConfigs
                IF OBJECT_ID('AiApiConfigs', 'U') IS NULL
                BEGIN
                    CREATE TABLE [AiApiConfigs] (
                        [Id] int NOT NULL IDENTITY(1,1),
                        [ProviderName] nvarchar(50) NOT NULL,
                        [ApiKey] nvarchar(max) NOT NULL,
                        [ModelName] nvarchar(100) NOT NULL,
                        [IsEnabled] bit NOT NULL,
                        [SystemPrompt] nvarchar(max) NULL,
                        [UpdatedAt] datetime2 NOT NULL,
                        [UpdatedBy] nvarchar(150) NULL,
                        CONSTRAINT [PK_AiApiConfigs] PRIMARY KEY ([Id])
                    );
                END

                -- AuditLogs
                IF OBJECT_ID('AuditLogs', 'U') IS NULL
                BEGIN
                    CREATE TABLE [AuditLogs] (
                        [Id] int NOT NULL IDENTITY(1,1),
                        [ActorEmail] nvarchar(150) NOT NULL,
                        [ActorName] nvarchar(150) NOT NULL,
                        [Action] nvarchar(80) NOT NULL,
                        [EntityType] nvarchar(80) NOT NULL,
                        [EntityId] int NULL,
                        [Details] nvarchar(max) NOT NULL,
                        [CreatedAt] datetime2 NOT NULL,
                        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id])
                    );
                END

                -- InventoryVouchers
                IF OBJECT_ID('InventoryVouchers', 'U') IS NULL
                BEGIN
                    CREATE TABLE [InventoryVouchers] (
                        [Id] int NOT NULL IDENTITY(1,1),
                        [VoucherNumber] nvarchar(50) NOT NULL,
                        [Type] nvarchar(max) NOT NULL,
                        [VoucherDate] datetime2 NOT NULL,
                        [WarehouseName] nvarchar(max) NULL,
                        [SupplierId] int NULL,
                        [CustomerId] int NULL,
                        [PartnerName] nvarchar(max) NULL,
                        [DelivererName] nvarchar(max) NULL,
                        [WarehouseKeeperName] nvarchar(max) NULL,
                        [ReceiverName] nvarchar(max) NULL,
                        [AccountantName] nvarchar(max) NULL,
                        [ManagerName] nvarchar(max) NULL,
                        [CreatedByName] nvarchar(max) NULL,
                        [Note] nvarchar(max) NULL,
                        [TotalQuantity] int NOT NULL,
                        [TotalAmount] decimal(18,2) NOT NULL,
                        CONSTRAINT [PK_InventoryVouchers] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_InventoryVouchers_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]),
                        CONSTRAINT [FK_InventoryVouchers_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([Id])
                    );
                END
                ELSE IF EXISTS (SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id WHERE c.object_id = OBJECT_ID('InventoryVouchers') AND c.name = 'TotalAmount' AND t.name = 'float')
                BEGIN
                    SET @df = NULL;
                    SELECT @df = d.name FROM sys.default_constraints d JOIN sys.columns c ON d.parent_object_id = c.object_id AND d.parent_column_id = c.column_id WHERE d.parent_object_id = OBJECT_ID('InventoryVouchers') AND c.name = 'TotalAmount';
                    IF @df IS NOT NULL EXEC('ALTER TABLE [InventoryVouchers] DROP CONSTRAINT [' + @df + ']');
                    ALTER TABLE [InventoryVouchers] ALTER COLUMN [TotalAmount] decimal(18,2) NOT NULL;
                    ALTER TABLE [InventoryVouchers] ADD CONSTRAINT [DF_InventoryVouchers_TotalAmount] DEFAULT 0.0 FOR [TotalAmount];
                END

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_InventoryTransactions_VoucherId' AND object_id = OBJECT_ID('InventoryTransactions'))
                    CREATE INDEX [IX_InventoryTransactions_VoucherId] ON [InventoryTransactions] ([VoucherId]);
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_InventoryVouchers_CustomerId' AND object_id = OBJECT_ID('InventoryVouchers'))
                    CREATE INDEX [IX_InventoryVouchers_CustomerId] ON [InventoryVouchers] ([CustomerId]);
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_InventoryVouchers_SupplierId' AND object_id = OBJECT_ID('InventoryVouchers'))
                    CREATE INDEX [IX_InventoryVouchers_SupplierId] ON [InventoryVouchers] ([SupplierId]);

                IF OBJECT_ID('FK_InventoryTransactions_InventoryVouchers_VoucherId', 'F') IS NULL
                    ALTER TABLE [InventoryTransactions] ADD CONSTRAINT [FK_InventoryTransactions_InventoryVouchers_VoucherId] FOREIGN KEY ([VoucherId]) REFERENCES [InventoryVouchers] ([Id]);
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InventoryTransactions_InventoryVouchers_VoucherId",
                table: "InventoryTransactions");

            migrationBuilder.DropTable(
                name: "AiApiConfigs");

            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "InventoryVouchers");

            migrationBuilder.DropIndex(
                name: "IX_InventoryTransactions_VoucherId",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "CostPrice",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "ExpiryDate",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "ManufacturingDate",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CreatedByName",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveredAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveredByName",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveryAccuracyMeters",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveryAddressNote",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveryLatitude",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveryLongitude",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveryProofImageUrl",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaidAmount",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CostPrice",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "AccountantName",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "CreatedByName",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "DelivererName",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "LineTotal",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "ManagerName",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "PartnerName",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "ReceiverName",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "Unit",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "UnitPrice",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "VoucherId",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "VoucherNumber",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "WarehouseKeeperName",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "WarehouseName",
                table: "InventoryTransactions");

            migrationBuilder.AlterColumn<double>(
                name: "Price",
                table: "Products",
                type: "float",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)");

            migrationBuilder.AlterColumn<double>(
                name: "TotalAmount",
                table: "Orders",
                type: "float",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)");

            migrationBuilder.AlterColumn<double>(
                name: "Price",
                table: "OrderItems",
                type: "float",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)");

            migrationBuilder.AlterColumn<double>(
                name: "TotalPurchased",
                table: "Customers",
                type: "float",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)");
        }
    }
}
