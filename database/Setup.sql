
:ON ERROR EXIT
USE master;
GO
IF DB_ID(N'PharmaCoreLab') IS NOT NULL
    THROW 50001, 'Database exists. Use the existing installation.', 1;
GO
CREATE DATABASE PharmaCoreLab;
GO
USE PharmaCoreLab;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
CREATE TABLE dbo.Suppliers (
    Id int IDENTITY PRIMARY KEY,
    Name nvarchar(100) NOT NULL,
    Company nvarchar(100) NULL,
    Phone nvarchar(24) NULL
);
CREATE TABLE dbo.Customers (
    Id int IDENTITY PRIMARY KEY,
    Name nvarchar(100) NOT NULL,
    Phone nvarchar(24) NULL
);
CREATE TABLE dbo.Medicines (
    Id int IDENTITY PRIMARY KEY,
    Name nvarchar(100) NOT NULL,
    Category nvarchar(50) NOT NULL,
    BatchNumber nvarchar(40) NOT NULL,
    SupplierId int NOT NULL REFERENCES dbo.Suppliers(Id),
    Quantity int NOT NULL CHECK (Quantity BETWEEN 0 AND 100000),
    UnitPrice decimal(12,2) NOT NULL
        CHECK (UnitPrice > 0 AND UnitPrice <= 100000),
    ProductionDate date NOT NULL,
    ExpiryDate date NOT NULL,
    Version rowversion,
    UNIQUE (Name, BatchNumber),
    CHECK (ExpiryDate >= ProductionDate)
);
CREATE TABLE dbo.Sales (
    Id int IDENTITY PRIMARY KEY,
    SaleDate datetime2(0) NOT NULL DEFAULT SYSDATETIME()
);
CREATE TABLE dbo.SaleItems (
    SaleId int NOT NULL REFERENCES dbo.Sales(Id),
    MedicineId int NOT NULL REFERENCES dbo.Medicines(Id),
    Quantity int NOT NULL CHECK (Quantity > 0),
    UnitPrice decimal(12,2) NOT NULL CHECK (UnitPrice > 0),
    PRIMARY KEY (SaleId, MedicineId)
);
INSERT dbo.Suppliers (Name, Company)
VALUES (N'Demo Supplier', N'PharmaCorp');
DECLARE @supplier int = SCOPE_IDENTITY();
DECLARE @day date = CONVERT(date, GETDATE());
INSERT dbo.Customers (Name) VALUES (N'Demo Customer');
INSERT dbo.Medicines
    (Name, Category, BatchNumber, SupplierId, Quantity, UnitPrice,
     ProductionDate, ExpiryDate)
VALUES
    (N'Paracetamol', N'Analgesics', N'B101', @supplier, 45, 12.50,
     DATEADD(day,-180,@day), DATEADD(day,365,@day)),
    (N'Vitamin C', N'Vitamins', N'B102', @supplier, 8, 20.00,
     DATEADD(day,-60,@day), DATEADD(day,15,@day)),
    (N'Demo expired', N'General', N'B103', @supplier, 5, 5.00,
     DATEADD(day,-90,@day), DATEADD(day,-1,@day));
GO
CREATE VIEW dbo.SaleTotals AS
SELECT s.Id, s.SaleDate,
       SUM(i.Quantity * i.UnitPrice) AS Total
FROM dbo.Sales AS s
JOIN dbo.SaleItems AS i ON i.SaleId = s.Id
GROUP BY s.Id, s.SaleDate;
GO
COMMIT TRANSACTION;
GO
:r ".\database\UpgradeAccounts.sql"
