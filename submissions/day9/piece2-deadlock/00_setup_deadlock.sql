USE QuotesDb;
GO

DROP TABLE IF EXISTS dbo.Orders;
DROP TABLE IF EXISTS dbo.Products;
GO

CREATE TABLE dbo.Products (Id INT PRIMARY KEY, Name NVARCHAR(50) NOT NULL, Stock INT NOT NULL);
CREATE TABLE dbo.Orders   (Id INT PRIMARY KEY, Status NVARCHAR(20) NOT NULL, Quantity INT NOT NULL);
GO

INSERT INTO dbo.Products (Id, Name, Stock)       VALUES (1, N'Notebook', 50);
INSERT INTO dbo.Orders   (Id, Status, Quantity)  VALUES (1, N'Pending', 5);
GO

SELECT * FROM dbo.Products;
SELECT * FROM dbo.Orders;
GO

-- Trace flag 1222 writes deadlock details into the SQL Server error log
DBCC TRACEON (1222, -1);
GO
DBCC TRACESTATUS (1222);   -- Status should be 1