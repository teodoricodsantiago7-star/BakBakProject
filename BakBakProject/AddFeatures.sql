-- ====================================================================
-- Non-destructive update: payment, voids, stock log, discounts, notes,
-- login lockout and activity log.
-- Safe to run more than once. Run in SSMS BEFORE using the new build.
-- ====================================================================
USE BakBakDB;
GO

-- Orders: status (Completed / Voided), payment, who voided
IF COL_LENGTH('dbo.Orders', 'Status') IS NULL
    ALTER TABLE dbo.Orders ADD Status VARCHAR(20) NOT NULL
        CONSTRAINT DF_Orders_Status DEFAULT 'Completed';
GO
IF COL_LENGTH('dbo.Orders', 'PaymentMethod') IS NULL
    ALTER TABLE dbo.Orders ADD PaymentMethod VARCHAR(20) NULL;
GO
IF COL_LENGTH('dbo.Orders', 'AmountTendered') IS NULL
    ALTER TABLE dbo.Orders ADD AmountTendered DECIMAL(10,2) NULL;
GO
IF COL_LENGTH('dbo.Orders', 'VoidedAt') IS NULL
    ALTER TABLE dbo.Orders ADD VoidedAt DATETIME NULL;
GO
IF COL_LENGTH('dbo.Orders', 'VoidedBy') IS NULL
    ALTER TABLE dbo.Orders ADD VoidedBy INT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Orders_Status')
    ALTER TABLE dbo.Orders ADD CONSTRAINT CK_Orders_Status CHECK (Status IN ('Completed', 'Voided'));
GO

-- Stock movements (sales, voids, restocks, manual edits)
IF OBJECT_ID('dbo.StockLog', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.StockLog (
        LogID INT IDENTITY(1,1) PRIMARY KEY,
        ProductID INT NOT NULL,
        ChangeQty INT NOT NULL,
        Reason VARCHAR(100) NOT NULL,
        UserID INT NULL,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_StockLog_Products FOREIGN KEY (ProductID) REFERENCES dbo.Products(ProductID) ON DELETE CASCADE
    );
    CREATE NONCLUSTERED INDEX IX_StockLog_ProductID ON dbo.StockLog(ProductID);
END
GO

-- Discounts and order notes
IF COL_LENGTH('dbo.Orders', 'DiscountType') IS NULL
    ALTER TABLE dbo.Orders ADD DiscountType VARCHAR(30) NULL;
GO
IF COL_LENGTH('dbo.Orders', 'DiscountPercent') IS NULL
    ALTER TABLE dbo.Orders ADD DiscountPercent DECIMAL(5,2) NULL;
GO

IF OBJECT_ID('dbo.DiscountTypes', 'U') IS NULL
    CREATE TABLE dbo.DiscountTypes (
        DiscountTypeID INT IDENTITY(1,1) PRIMARY KEY,
        Name NVARCHAR(60) NOT NULL UNIQUE,
        Pct DECIMAL(5,2) NOT NULL CHECK (Pct > 0 AND Pct <= 100),
        RequiresCard BIT NOT NULL DEFAULT 1,
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE());
GO
IF NOT EXISTS (SELECT 1 FROM dbo.DiscountTypes)
    INSERT INTO dbo.DiscountTypes (Name, Pct, RequiresCard) VALUES
        ('Senior Citizen', 20, 1), ('PWD', 20, 1), ('Solo Parent', 10, 1), ('Member Card', 10, 1);
GO
IF COL_LENGTH('dbo.Orders', 'DiscountCardNo') IS NULL
    ALTER TABLE dbo.Orders ADD DiscountCardNo NVARCHAR(40) NULL, DiscountHolder NVARCHAR(100) NULL, DiscountTypeID INT NULL;
GO
GO
IF COL_LENGTH('dbo.Orders', 'DiscountAmount') IS NULL
    ALTER TABLE dbo.Orders ADD DiscountAmount DECIMAL(10,2) NOT NULL
        CONSTRAINT DF_Orders_DiscountAmount DEFAULT 0;
GO
IF COL_LENGTH('dbo.OrderDetails', 'Note') IS NULL
    ALTER TABLE dbo.OrderDetails ADD Note VARCHAR(100) NULL;
GO

-- Login lockout
IF COL_LENGTH('dbo.Users', 'FailedAttempts') IS NULL
    ALTER TABLE dbo.Users ADD FailedAttempts INT NOT NULL
        CONSTRAINT DF_Users_FailedAttempts DEFAULT 0;
GO
IF COL_LENGTH('dbo.Users', 'LockedUntil') IS NULL
    ALTER TABLE dbo.Users ADD LockedUntil DATETIME NULL;
GO

-- Activity log (logins, price changes, deletions, voids, backups ...)
IF OBJECT_ID('dbo.ActivityLog', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ActivityLog (
        LogID INT IDENTITY(1,1) PRIMARY KEY,
        UserID INT NULL,
        Action VARCHAR(50) NOT NULL,
        Detail VARCHAR(300) NULL,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO

-- Admin password recovery key (only its hash is stored)
IF COL_LENGTH('dbo.Users', 'RecoveryHash') IS NULL
    ALTER TABLE dbo.Users ADD RecoveryHash VARCHAR(255) NULL;
GO

-- Partial refunds
IF COL_LENGTH('dbo.OrderDetails', 'RefundedQty') IS NULL
    ALTER TABLE dbo.OrderDetails ADD RefundedQty INT NOT NULL
        CONSTRAINT DF_OrderDetails_RefundedQty DEFAULT 0;
GO
IF COL_LENGTH('dbo.Orders', 'RefundedAmount') IS NULL
    ALTER TABLE dbo.Orders ADD RefundedAmount DECIMAL(10,2) NOT NULL
        CONSTRAINT DF_Orders_RefundedAmount DEFAULT 0;
GO

-- End-of-day cash count
IF OBJECT_ID('dbo.DayClose', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.DayClose (
        CloseID INT IDENTITY(1,1) PRIMARY KEY,
        UserID INT NULL,
        OpeningFloat DECIMAL(10,2) NOT NULL,
        CashSales DECIMAL(10,2) NOT NULL,
        ExpectedCash DECIMAL(10,2) NOT NULL,
        CountedCash DECIMAL(10,2) NOT NULL,
        Notes VARCHAR(200) NULL,
        CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO

-- Archive instead of delete: rows stay in the database, hidden from the app until restored
IF COL_LENGTH('dbo.Products', 'IsArchived') IS NULL
    ALTER TABLE dbo.Products ADD IsArchived BIT NOT NULL CONSTRAINT DF_Products_IsArchived DEFAULT 0,
        ArchivedAt DATETIME NULL, ArchivedBy INT NULL;
GO
IF COL_LENGTH('dbo.Suppliers', 'IsArchived') IS NULL
    ALTER TABLE dbo.Suppliers ADD IsArchived BIT NOT NULL CONSTRAINT DF_Suppliers_IsArchived DEFAULT 0,
        ArchivedAt DATETIME NULL, ArchivedBy INT NULL;
GO
IF COL_LENGTH('dbo.Categories', 'IsArchived') IS NULL
    ALTER TABLE dbo.Categories ADD IsArchived BIT NOT NULL CONSTRAINT DF_Categories_IsArchived DEFAULT 0,
        ArchivedAt DATETIME NULL, ArchivedBy INT NULL;
GO
IF COL_LENGTH('dbo.Users', 'IsArchived') IS NULL
    ALTER TABLE dbo.Users ADD IsArchived BIT NOT NULL CONSTRAINT DF_Users_IsArchived DEFAULT 0,
        ArchivedAt DATETIME NULL, ArchivedBy INT NULL;
GO

-- "Stay signed in": only a hash of the token is stored; the token itself stays on the user's computer
IF COL_LENGTH('dbo.Users', 'SessionHash') IS NULL
    ALTER TABLE dbo.Users ADD SessionHash VARCHAR(255) NULL, SessionAt DATETIME NULL;
GO

-- A product with stock is never "Out of Stock", and one with no stock is never "Available"
UPDATE dbo.Products SET Status = 'Available' WHERE Status = 'Out of Stock' AND CurrentStock > 0;
UPDATE dbo.Products SET Status = 'Out of Stock' WHERE Status = 'Available' AND CurrentStock <= 0;
GO

IF OBJECT_ID('dbo.trg_ProductStatusFromStock', 'TR') IS NOT NULL DROP TRIGGER dbo.trg_ProductStatusFromStock;
GO
CREATE TRIGGER dbo.trg_ProductStatusFromStock ON dbo.Products AFTER INSERT, UPDATE AS
BEGIN
    SET NOCOUNT ON;
    UPDATE p SET Status = CASE WHEN p.CurrentStock > 0 THEN 'Available' ELSE 'Out of Stock' END
    FROM dbo.Products p JOIN inserted i ON i.ProductID = p.ProductID
    WHERE p.Status <> 'Discontinued'
      AND p.Status <> CASE WHEN p.CurrentStock > 0 THEN 'Available' ELSE 'Out of Stock' END;
END
GO

SELECT 'Done' AS Result;
GO
