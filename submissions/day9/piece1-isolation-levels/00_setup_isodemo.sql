USE QuotesDb;
GO

-- Check - default locking behaviour (READ COMMITED setting)
SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = 'QuotesDb';
GO

DROP TABLE IF EXISTS dbo.IsoDemo;
GO

CREATE TABLE dbo.IsoDemo (
    Id      INT PRIMARY KEY,
    Name    NVARCHAR(50) NOT NULL,
    Balance INT NOT NULL
);
GO

INSERT INTO dbo.IsoDemo (Id, Name, Balance) VALUES
(1, N'Shreyas', 8000),
(2, N'Rohan',   4000),
(3, N'Kiran', 6000);
GO

SELECT * FROM dbo.IsoDemo;
