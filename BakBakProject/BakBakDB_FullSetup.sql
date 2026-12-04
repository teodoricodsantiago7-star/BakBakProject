-- =====================================================================
-- BAKBAK Boneless Fried Chicken - complete database setup (SQL Server)
--
--   * Fresh install : creates BakBakDB, every table, view and trigger, and starter data.
--   * Existing DB   : safe to run again. It only adds what is missing and never deletes data.
--
-- Run it in SSMS (connected to your SQL Server / SQLEXPRESS instance), then start the app.
-- First sign-in on a fresh install:  username  admin   password  admin123
--   -> change that password right away (name menu > Change my password).
-- The starter menu uses PLACEHOLDER PRICES and stock of 50 each. Edit them in the app
-- (Settings > Menu & prices, or Products). Starter data is only added to an EMPTY database.
-- =====================================================================
IF DB_ID('BakBakDB') IS NULL CREATE DATABASE BakBakDB;
GO
USE BakBakDB;
GO

-- ---------------------------------------------------------------------
-- 1. Tables
-- ---------------------------------------------------------------------
IF OBJECT_ID('dbo.Users', 'U') IS NULL
CREATE TABLE dbo.Users (
    UserID         INT IDENTITY(1,1) PRIMARY KEY,
    FullName       VARCHAR(100) NOT NULL,
    Username       VARCHAR(50)  NOT NULL CONSTRAINT UQ_Users_Username UNIQUE,
    PasswordHash   VARCHAR(255) NOT NULL,                 -- PBKDF2$iterations$salt$hash (never plain text)
    Role           VARCHAR(20)  NOT NULL CONSTRAINT CK_Users_Role   CHECK (Role   IN ('Admin', 'Staff')),
    Status         VARCHAR(20)  NOT NULL CONSTRAINT DF_Users_Status DEFAULT 'Active'
                                         CONSTRAINT CK_Users_Status CHECK (Status IN ('Active', 'Inactive')),
    CreatedAt      DATETIME     NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT GETDATE()
);
GO

IF OBJECT_ID('dbo.Categories', 'U') IS NULL
CREATE TABLE dbo.Categories (
    CategoryID     INT IDENTITY(1,1) PRIMARY KEY,
    CategoryCode   VARCHAR(20)  NOT NULL CONSTRAINT UQ_Categories_Code UNIQUE,
    CategoryName   VARCHAR(100) NOT NULL
);
GO

IF OBJECT_ID('dbo.Suppliers', 'U') IS NULL
CREATE TABLE dbo.Suppliers (
    SupplierID     INT IDENTITY(1,1) PRIMARY KEY,
    SupplierCode   VARCHAR(20)  NOT NULL CONSTRAINT UQ_Suppliers_Code UNIQUE,
    Name           VARCHAR(100) NOT NULL,
    ContactPerson  VARCHAR(100) NULL,
    ContactNumber  VARCHAR(30)  NULL,
    City           VARCHAR(100) NULL
);
GO

IF OBJECT_ID('dbo.Products', 'U') IS NULL
CREATE TABLE dbo.Products (
    ProductID      INT IDENTITY(1,1) PRIMARY KEY,
    ProductCode    VARCHAR(20)   NOT NULL CONSTRAINT UQ_Products_Code UNIQUE,
    Name           VARCHAR(100)  NOT NULL,
    SizeOrVariant  VARCHAR(50)   NULL,
    CategoryID     INT           NOT NULL CONSTRAINT FK_Products_Categories REFERENCES dbo.Categories(CategoryID),
    SupplierID     INT           NOT NULL CONSTRAINT FK_Products_Suppliers  REFERENCES dbo.Suppliers(SupplierID),
    UnitPrice      DECIMAL(10,2) NOT NULL CONSTRAINT CK_Products_Price CHECK (UnitPrice >= 0),
    CurrentStock   INT           NOT NULL CONSTRAINT DF_Products_Stock DEFAULT 0
                                          CONSTRAINT CK_Products_Stock CHECK (CurrentStock >= 0),
    MinimumStockThreshold INT    NOT NULL CONSTRAINT DF_Products_Min DEFAULT 10,
    ExpirationDate DATE          NULL,
    Status         VARCHAR(20)   NOT NULL CONSTRAINT DF_Products_Status DEFAULT 'Available'
                                          CONSTRAINT CK_Products_Status CHECK (Status IN ('Available', 'Out of Stock', 'Discontinued'))
);
GO

IF OBJECT_ID('dbo.Orders', 'U') IS NULL
CREATE TABLE dbo.Orders (
    OrderID        INT IDENTITY(1,1) PRIMARY KEY,
    OrderDate      DATETIME      NOT NULL CONSTRAINT DF_Orders_Date DEFAULT GETDATE(),
    OrderType      VARCHAR(20)   NOT NULL CONSTRAINT CK_Orders_Type CHECK (OrderType IN ('Dine-in', 'Take-out')),
    UserID         INT           NOT NULL CONSTRAINT FK_Orders_Users REFERENCES dbo.Users(UserID),
    TotalAmount    DECIMAL(10,2) NOT NULL
);
GO

IF OBJECT_ID('dbo.OrderDetails', 'U') IS NULL
CREATE TABLE dbo.OrderDetails (
    OrderDetailID  INT IDENTITY(1,1) PRIMARY KEY,
    OrderID        INT           NOT NULL CONSTRAINT FK_OrderDetails_Orders   REFERENCES dbo.Orders(OrderID),
    ProductID      INT           NOT NULL CONSTRAINT FK_OrderDetails_Products REFERENCES dbo.Products(ProductID),
    Quantity       INT           NOT NULL CONSTRAINT CK_OrderDetails_Qty CHECK (Quantity > 0),
    Price          DECIMAL(10,2) NOT NULL,                -- the price at the time of sale
    Subtotal       DECIMAL(10,2) NOT NULL,
    CONSTRAINT UQ_OrderDetails_Line UNIQUE (OrderID, ProductID)
);
GO

IF OBJECT_ID('dbo.DailySalesSummary', 'U') IS NULL
CREATE TABLE dbo.DailySalesSummary (
    SummaryDate    DATE          NOT NULL PRIMARY KEY,
    TotalOrders    INT           NOT NULL CONSTRAINT DF_DSS_Orders  DEFAULT 0,
    TotalRevenue   DECIMAL(12,2) NOT NULL CONSTRAINT DF_DSS_Revenue DEFAULT 0
);
GO

-- ---------------------------------------------------------------------
-- 2. Columns added by later versions (does nothing if they already exist)
-- ---------------------------------------------------------------------
IF COL_LENGTH('dbo.Orders', 'Status') IS NULL
    ALTER TABLE dbo.Orders ADD Status VARCHAR(20) NOT NULL CONSTRAINT DF_Orders_Status DEFAULT 'Completed';
GO
IF COL_LENGTH('dbo.Orders', 'PaymentMethod') IS NULL ALTER TABLE dbo.Orders ADD PaymentMethod VARCHAR(20) NULL;
GO
IF COL_LENGTH('dbo.Orders', 'AmountTendered') IS NULL ALTER TABLE dbo.Orders ADD AmountTendered DECIMAL(10,2) NULL;
GO
IF COL_LENGTH('dbo.Orders', 'VoidedAt') IS NULL ALTER TABLE dbo.Orders ADD VoidedAt DATETIME NULL;
GO
IF COL_LENGTH('dbo.Orders', 'VoidedBy') IS NULL ALTER TABLE dbo.Orders ADD VoidedBy INT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Orders_Status')
    ALTER TABLE dbo.Orders ADD CONSTRAINT CK_Orders_Status CHECK (Status IN ('Completed', 'Voided'));
GO
IF COL_LENGTH('dbo.Orders', 'DiscountType') IS NULL ALTER TABLE dbo.Orders ADD DiscountType VARCHAR(30) NULL;
GO
IF COL_LENGTH('dbo.Orders', 'DiscountPercent') IS NULL ALTER TABLE dbo.Orders ADD DiscountPercent DECIMAL(5,2) NULL;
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
    ALTER TABLE dbo.Orders ADD DiscountAmount DECIMAL(10,2) NOT NULL CONSTRAINT DF_Orders_DiscountAmount DEFAULT 0;
GO
IF COL_LENGTH('dbo.Orders', 'RefundedAmount') IS NULL
    ALTER TABLE dbo.Orders ADD RefundedAmount DECIMAL(10,2) NOT NULL CONSTRAINT DF_Orders_RefundedAmount DEFAULT 0;
GO
IF COL_LENGTH('dbo.OrderDetails', 'Note') IS NULL ALTER TABLE dbo.OrderDetails ADD Note VARCHAR(100) NULL;
GO
IF COL_LENGTH('dbo.OrderDetails', 'RefundedQty') IS NULL
    ALTER TABLE dbo.OrderDetails ADD RefundedQty INT NOT NULL CONSTRAINT DF_OrderDetails_RefundedQty DEFAULT 0;
GO

-- sign-in lockout, recovery key, "stay signed in"
IF COL_LENGTH('dbo.Users', 'FailedAttempts') IS NULL
    ALTER TABLE dbo.Users ADD FailedAttempts INT NOT NULL CONSTRAINT DF_Users_FailedAttempts DEFAULT 0;
GO
IF COL_LENGTH('dbo.Users', 'LockedUntil') IS NULL ALTER TABLE dbo.Users ADD LockedUntil DATETIME NULL;
GO
IF COL_LENGTH('dbo.Users', 'RecoveryHash') IS NULL ALTER TABLE dbo.Users ADD RecoveryHash VARCHAR(255) NULL;
GO
IF COL_LENGTH('dbo.Users', 'SessionHash') IS NULL
    ALTER TABLE dbo.Users ADD SessionHash VARCHAR(255) NULL, SessionAt DATETIME NULL;
GO

-- archive instead of delete (rows stay in the database and can be restored)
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

-- ---------------------------------------------------------------------
-- 3. History tables
-- ---------------------------------------------------------------------
IF OBJECT_ID('dbo.StockLog', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.StockLog (
        LogID     INT IDENTITY(1,1) PRIMARY KEY,
        ProductID INT          NOT NULL,
        ChangeQty INT          NOT NULL,                  -- + in, - out
        Reason    VARCHAR(100) NOT NULL,
        UserID    INT          NULL,
        CreatedAt DATETIME     NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_StockLog_Products FOREIGN KEY (ProductID) REFERENCES dbo.Products(ProductID) ON DELETE CASCADE
    );
    CREATE NONCLUSTERED INDEX IX_StockLog_ProductID ON dbo.StockLog(ProductID);
END
GO

IF OBJECT_ID('dbo.ActivityLog', 'U') IS NULL
    CREATE TABLE dbo.ActivityLog (
        LogID     INT IDENTITY(1,1) PRIMARY KEY,
        UserID    INT          NULL,
        Action    VARCHAR(50)  NOT NULL,
        Detail    VARCHAR(300) NULL,
        CreatedAt DATETIME     NOT NULL DEFAULT GETDATE()
    );
GO

IF OBJECT_ID('dbo.DayClose', 'U') IS NULL
    CREATE TABLE dbo.DayClose (
        CloseID      INT IDENTITY(1,1) PRIMARY KEY,
        UserID       INT           NULL,
        OpeningFloat DECIMAL(10,2) NOT NULL,
        CashSales    DECIMAL(10,2) NOT NULL,
        ExpectedCash DECIMAL(10,2) NOT NULL,
        CountedCash  DECIMAL(10,2) NOT NULL,
        Notes        VARCHAR(200)  NULL,
        CreatedAt    DATETIME      NOT NULL DEFAULT GETDATE()
    );
GO

-- ---------------------------------------------------------------------
-- 4. Indexes (speed up reports, search and sign-in)
-- ---------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Orders_OrderDate')
    CREATE NONCLUSTERED INDEX IX_Orders_OrderDate ON dbo.Orders(OrderDate) INCLUDE (Status, TotalAmount, UserID);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_OrderDetails_ProductID')
    CREATE NONCLUSTERED INDEX IX_OrderDetails_ProductID ON dbo.OrderDetails(ProductID);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Products_Category')
    CREATE NONCLUSTERED INDEX IX_Products_Category ON dbo.Products(CategoryID, SupplierID);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ActivityLog_UserID')
    CREATE NONCLUSTERED INDEX IX_ActivityLog_UserID ON dbo.ActivityLog(UserID, LogID);
GO

-- ---------------------------------------------------------------------
-- 5. Views used by the dashboard and reminders
-- ---------------------------------------------------------------------
CREATE OR ALTER VIEW dbo.vw_LowStockAlerts AS
    SELECT ProductID, ProductCode, Name, SizeOrVariant, CurrentStock, MinimumStockThreshold
    FROM dbo.Products
    WHERE IsArchived = 0 AND Status <> 'Discontinued' AND CurrentStock <= MinimumStockThreshold;
GO

CREATE OR ALTER VIEW dbo.vw_ExpiryReminders AS
    SELECT ProductID, ProductCode, Name, SizeOrVariant, ExpirationDate, CurrentStock
    FROM dbo.Products
    WHERE IsArchived = 0 AND ExpirationDate IS NOT NULL
      AND ExpirationDate >= CAST(GETDATE() AS DATE)
      AND ExpirationDate <= DATEADD(day, 30, CAST(GETDATE() AS DATE));
GO

-- ---------------------------------------------------------------------
-- 6. Triggers
-- ---------------------------------------------------------------------
-- A sale takes its quantity out of stock. (Skipped if your database already has a different
-- trigger on OrderDetails doing the same job, so stock is never deducted twice.)
IF OBJECT_ID('dbo.trg_DeductStockOnOrder', 'TR') IS NOT NULL DROP TRIGGER dbo.trg_DeductStockOnOrder;
GO
IF NOT EXISTS (SELECT 1 FROM sys.triggers WHERE parent_id = OBJECT_ID('dbo.OrderDetails'))
    EXEC('CREATE TRIGGER dbo.trg_DeductStockOnOrder ON dbo.OrderDetails AFTER INSERT AS
    BEGIN
        SET NOCOUNT ON;
        UPDATE p SET CurrentStock = p.CurrentStock - s.Qty
        FROM dbo.Products p
        JOIN (SELECT ProductID, SUM(Quantity) AS Qty FROM inserted GROUP BY ProductID) s ON s.ProductID = p.ProductID;
    END');
GO

-- Status follows stock: stock above 0 is never "Out of Stock", no stock is never "Available"
UPDATE dbo.Products SET Status = 'Available'    WHERE Status = 'Out of Stock' AND CurrentStock > 0;
UPDATE dbo.Products SET Status = 'Out of Stock' WHERE Status = 'Available'    AND CurrentStock <= 0;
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

-- ---------------------------------------------------------------------
-- 7. Starter data (only when the tables are empty)
-- ---------------------------------------------------------------------
-- default admin: admin / admin123  (CHANGE IT after the first sign-in)
IF NOT EXISTS (SELECT 1 FROM dbo.Users)
    INSERT INTO dbo.Users (FullName, Username, PasswordHash, Role, Status)
    VALUES (N'Administrator', 'admin', 'PBKDF2$100000$5Xl2PKM77v5yodyOYj9qGA==$7tI6NakxaEZrDJiDv/rf4lGNMkX1Y+V1cwUgYWttNXs=', 'Admin', 'Active');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Categories)
    INSERT INTO dbo.Categories (CategoryCode, CategoryName) VALUES
        ('CAT-RICE', N'Rice Meal'), ('CAT-KPOP', N'K-pop Bowl'), ('CAT-CHK', N'Chicken'),
        ('CAT-NDL',  N'Noodles'),   ('CAT-SNK',  N'Snacks'),     ('CAT-FRY', N'Fries'),
        ('CAT-DRK',  N'Drinks'),    ('CAT-DIP',  N'Dips'),       ('CAT-SIDE', N'Sides');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Suppliers)
    INSERT INTO dbo.Suppliers (SupplierCode, Name, ContactPerson, ContactNumber, City)
    VALUES ('SUP-01', N'Main Supplier', NULL, NULL, NULL);
GO

-- PLACEHOLDER PRICES: edit them in the app. Product codes PRD-001..073 match the menu screens.
IF NOT EXISTS (SELECT 1 FROM dbo.Products)
BEGIN
    DECLARE @sup INT = (SELECT TOP 1 SupplierID FROM dbo.Suppliers ORDER BY SupplierID);

    INSERT INTO dbo.Products (ProductCode, Name, SizeOrVariant, CategoryID, SupplierID, UnitPrice, CurrentStock, MinimumStockThreshold, Status)
    SELECT v.Code, v.Name, v.Variant, c.CategoryID, @sup, v.Price, 50, 10, 'Available'
    FROM (VALUES
    ('PRD-001', N'Original', N'2pcs', 'CAT-RICE', 99),
    ('PRD-002', N'Original', N'3pcs', 'CAT-RICE', 129),
    ('PRD-003', N'Soy Garlic', N'2pcs', 'CAT-RICE', 99),
    ('PRD-004', N'Soy Garlic', N'3pcs', 'CAT-RICE', 129),
    ('PRD-005', N'Bakbak Special', N'2pcs', 'CAT-RICE', 99),
    ('PRD-006', N'Bakbak Special', N'3pcs', 'CAT-RICE', 129),
    ('PRD-007', N'Smokey BBQ', N'2pcs', 'CAT-RICE', 99),
    ('PRD-008', N'Smokey BBQ', N'3pcs', 'CAT-RICE', 129),
    ('PRD-009', N'Jack Daniels', N'2pcs', 'CAT-RICE', 99),
    ('PRD-010', N'Jack Daniels', N'3pcs', 'CAT-RICE', 129),
    ('PRD-011', N'Garlic Parmesan', N'2pcs', 'CAT-RICE', 99),
    ('PRD-012', N'Garlic Parmesan', N'3pcs', 'CAT-RICE', 129),
    ('PRD-013', N'Yangnyeom', N'2pcs', 'CAT-RICE', 99),
    ('PRD-014', N'Yangnyeom', N'3pcs', 'CAT-RICE', 129),
    ('PRD-015', N'Salted Egg', N'2pcs', 'CAT-RICE', 99),
    ('PRD-016', N'Salted Egg', N'3pcs', 'CAT-RICE', 129),
    ('PRD-017', N'White Cheddar', N'2pcs', 'CAT-RICE', 99),
    ('PRD-018', N'White Cheddar', N'3pcs', 'CAT-RICE', 129),
    ('PRD-019', N'Original', NULL, 'CAT-KPOP', 149),
    ('PRD-020', N'Bakbak Special', NULL, 'CAT-KPOP', 149),
    ('PRD-021', N'Soy Garlic', NULL, 'CAT-KPOP', 149),
    ('PRD-022', N'Original', N'6pcs', 'CAT-CHK', 199),
    ('PRD-023', N'Original', N'12pcs', 'CAT-CHK', 369),
    ('PRD-024', N'Bakbak Special', N'6pcs', 'CAT-CHK', 199),
    ('PRD-025', N'Bakbak Special', N'12pcs', 'CAT-CHK', 369),
    ('PRD-026', N'Soy Garlic', N'6pcs', 'CAT-CHK', 199),
    ('PRD-027', N'Soy Garlic', N'12pcs', 'CAT-CHK', 369),
    ('PRD-028', N'Smokey BBQ', N'6pcs', 'CAT-CHK', 199),
    ('PRD-029', N'Smokey BBQ', N'12pcs', 'CAT-CHK', 369),
    ('PRD-030', N'Jack Daniels', N'6pcs', 'CAT-CHK', 199),
    ('PRD-031', N'Jack Daniels', N'12pcs', 'CAT-CHK', 369),
    ('PRD-032', N'White Cheddar', N'6pcs', 'CAT-CHK', 199),
    ('PRD-033', N'White Cheddar', N'12pcs', 'CAT-CHK', 369),
    ('PRD-034', N'Garlic Parmesan', N'6pcs', 'CAT-CHK', 199),
    ('PRD-035', N'Garlic Parmesan', N'12pcs', 'CAT-CHK', 369),
    ('PRD-036', N'Yangnyeom', N'6pcs', 'CAT-CHK', 199),
    ('PRD-037', N'Yangnyeom', N'12pcs', 'CAT-CHK', 369),
    ('PRD-038', N'Salted Egg', N'6pcs', 'CAT-CHK', 199),
    ('PRD-039', N'Salted Egg', N'12pcs', 'CAT-CHK', 369),
    ('PRD-040', N'Samyang Carbonara', NULL, 'CAT-NDL', 120),
    ('PRD-041', N'Samyang Carbonara with Chicken', NULL, 'CAT-NDL', 179),
    ('PRD-042', N'BBuringkle', NULL, 'CAT-SNK', 89),
    ('PRD-043', N'Sour Cheese Cheese Balls', NULL, 'CAT-SNK', 89),
    ('PRD-044', N'Original Cheese Balls', NULL, 'CAT-SNK', 89),
    ('PRD-045', N'Sotteok', NULL, 'CAT-SNK', 99),
    ('PRD-046', N'Spicy Tteokbokki', NULL, 'CAT-SNK', 109),
    ('PRD-047', N'Plain Fries', NULL, 'CAT-FRY', 69),
    ('PRD-048', N'Truffle Fries', NULL, 'CAT-FRY', 99),
    ('PRD-049', N'Nori Nori Fries', NULL, 'CAT-FRY', 89),
    ('PRD-050', N'Sour Cheese Fries', NULL, 'CAT-FRY', 89),
    ('PRD-051', N'BBQ Overload Fries', NULL, 'CAT-FRY', 119),
    ('PRD-052', N'Bottled Water', NULL, 'CAT-DRK', 25),
    ('PRD-053', N'Lipton Soda', NULL, 'CAT-DRK', 45),
    ('PRD-054', N'Sprite', NULL, 'CAT-DRK', 45),
    ('PRD-055', N'Coke', NULL, 'CAT-DRK', 45),
    ('PRD-056', N'Rite n Lite', NULL, 'CAT-DRK', 45),
    ('PRD-057', N'Coke 1.5L', NULL, 'CAT-DRK', 85),
    ('PRD-058', N'Jinro Soju', NULL, 'CAT-DRK', 119),
    ('PRD-059', N'Yakult', NULL, 'CAT-DRK', 25),
    ('PRD-060', N'Ranch Dip', N'Small', 'CAT-DIP', 15),
    ('PRD-061', N'Ranch Dip', N'Large', 'CAT-DIP', 25),
    ('PRD-062', N'Cheese Dip', N'Small', 'CAT-DIP', 15),
    ('PRD-063', N'Cheese Dip', N'Large', 'CAT-DIP', 25),
    ('PRD-064', N'Korean Mayo Dip', N'Small', 'CAT-DIP', 15),
    ('PRD-065', N'Korean Mayo Dip', N'Large', 'CAT-DIP', 25),
    ('PRD-066', N'Plain Rice', NULL, 'CAT-SIDE', 25),
    ('PRD-067', N'Kimchi Fried Rice', NULL, 'CAT-SIDE', 69),
    ('PRD-068', N'Radish Pickle', NULL, 'CAT-SIDE', 20),
    ('PRD-069', N'Add Sauce', NULL, 'CAT-SIDE', 15),
    ('PRD-070', N'Kimchi', NULL, 'CAT-SIDE', 30),
    ('PRD-071', N'Kimchi Tub', NULL, 'CAT-SIDE', 120),
    ('PRD-072', N'San Mig Light', NULL, 'CAT-DRK', 75),
    ('PRD-073', N'Snow Bear', NULL, 'CAT-DRK', 75)
    ) AS v (Code, Name, Variant, CatCode, Price)
    JOIN dbo.Categories c ON c.CategoryCode = v.CatCode;
END
GO

-- ---------------------------------------------------------------------
-- 8. Check
-- ---------------------------------------------------------------------
SELECT (SELECT COUNT(*) FROM dbo.Users)      AS Users,
       (SELECT COUNT(*) FROM dbo.Categories) AS Categories,
       (SELECT COUNT(*) FROM dbo.Suppliers)  AS Suppliers,
       (SELECT COUNT(*) FROM dbo.Products)   AS Products,
       'BakBakDB is ready' AS Result;
GO
