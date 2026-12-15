using Microsoft.EntityFrameworkCore;

namespace GadgetHubAPI.Data
{
    public static class SchemaUpdater
    {
        private const string Sql = @"
IF OBJECT_ID(N'[Enquiries]') IS NULL
CREATE TABLE [Enquiries] (
    [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_Enquiries] PRIMARY KEY,
    [Name] nvarchar(100) NOT NULL,
    [Email] nvarchar(200) NOT NULL,
    [Subject] nvarchar(200) NOT NULL,
    [Message] nvarchar(2000) NOT NULL,
    [Status] nvarchar(30) NOT NULL,
    [AdminReply] nvarchar(2000) NULL,
    [CustomerId] int NULL,
    [CreatedAt] datetime2 NOT NULL,
    [RepliedAt] datetime2 NULL
);
IF OBJECT_ID(N'[CustomerCarts]') IS NULL
CREATE TABLE [CustomerCarts] (
    [CustomerId] int NOT NULL CONSTRAINT [PK_CustomerCarts] PRIMARY KEY,
    [ItemsJson] nvarchar(max) NOT NULL,
    [UpdatedAt] datetime2 NOT NULL
);
IF OBJECT_ID(N'[AppSettings]') IS NULL
CREATE TABLE [AppSettings] (
    [Key] nvarchar(100) NOT NULL CONSTRAINT [PK_AppSettings] PRIMARY KEY,
    [Value] nvarchar(500) NOT NULL
);
IF OBJECT_ID(N'[ProductSelections]') IS NULL
CREATE TABLE [ProductSelections] (
    [ProductId] int NOT NULL CONSTRAINT [PK_ProductSelections] PRIMARY KEY,
    [PinnedDistributor] nvarchar(50) NULL,
    [IsHidden] bit NOT NULL,
    [UpdatedAt] datetime2 NOT NULL
);
IF OBJECT_ID(N'[AdminAccounts]') IS NULL
CREATE TABLE [AdminAccounts] (
    [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_AdminAccounts] PRIMARY KEY,
    [Email] nvarchar(200) NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [PasswordHash] nvarchar(500) NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [LastLoginAt] datetime2 NULL,
    CONSTRAINT [IX_AdminAccounts_Email] UNIQUE ([Email])
);
IF OBJECT_ID(N'[AdminSessions]') IS NULL
CREATE TABLE [AdminSessions] (
    [SessionId] nvarchar(100) NOT NULL CONSTRAINT [PK_AdminSessions] PRIMARY KEY,
    [AdminAccountId] int NOT NULL CONSTRAINT [FK_AdminSessions_AdminAccounts] REFERENCES [AdminAccounts] ([Id]) ON DELETE CASCADE,
    [CreatedAt] datetime2 NOT NULL,
    [ExpiresAt] datetime2 NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AdminSessions_AdminAccountId' AND object_id = OBJECT_ID(N'[AdminSessions]'))
CREATE INDEX [IX_AdminSessions_AdminAccountId] ON [AdminSessions] ([AdminAccountId]);
IF COL_LENGTH(N'Orders', N'IsDeleted') IS NULL
ALTER TABLE [Orders] ADD [IsDeleted] bit NOT NULL CONSTRAINT [DF_Orders_IsDeleted] DEFAULT 0;
IF COL_LENGTH(N'Orders', N'ShippingAddress') IS NULL
ALTER TABLE [Orders] ADD [ShippingAddress] nvarchar(500) NULL;
IF COL_LENGTH(N'Orders', N'ShippingPhone') IS NULL
ALTER TABLE [Orders] ADD [ShippingPhone] nvarchar(30) NULL;
IF COL_LENGTH(N'Products', N'Specifications') IS NULL
ALTER TABLE [Products] ADD [Specifications] nvarchar(2000) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Orders_OrderNumber' AND object_id = OBJECT_ID(N'[Orders]'))
CREATE INDEX [IX_Orders_OrderNumber] ON [Orders] ([OrderNumber]);";

        public static async Task EnsureAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<GadgetHubDBContext>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<GadgetHubDBContext>>();
            if (!context.Database.IsRelational()) return;
            try
            {
                await context.Database.ExecuteSqlRawAsync(Sql);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Schema update failed");
            }
        }
    }
}
