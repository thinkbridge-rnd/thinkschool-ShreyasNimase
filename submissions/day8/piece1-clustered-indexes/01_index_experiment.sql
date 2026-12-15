USE QuotesDb;
GO
SET STATISTICS IO ON;
GO

-- BEFORE, no index on the table 

-- Query 1
SELECT * FROM dbo.QuotesBig WHERE QuoteId = 50000;

-- Query 2
SELECT QuoteId, AuthorId FROM dbo.QuotesBig WHERE AuthorId = 500;

-- Query 3
SELECT QuoteId, CreatedAt FROM dbo.QuotesBig
WHERE CreatedAt >= '2026-12-14' AND CreatedAt < '2026-12-15';
GO


--- AFTER

-- STEP 3: clustered index
CREATE CLUSTERED INDEX CIX_QuotesBig_QuoteId ON dbo.QuotesBig (QuoteId);
GO

SELECT * FROM dbo.QuotesBig WHERE QuoteId = 50000;
GO

-- for cost with only the clustered index, then Query 1 again
INSERT INTO dbo.QuotesBig (QuoteId, AuthorId, Text, CreatedAt) VALUES
(100001, 1, N'Test quote 1', '2026-12-15'),
(100002, 2, N'Test quote 2', '2026-12-15'),
(100003, 3, N'Test quote 3', '2026-12-15'),
(100004, 4, N'Test quote 4', '2026-12-15'),
(100005, 5, N'Test quote 5', '2026-12-15');

DELETE FROM dbo.QuotesBig WHERE QuoteId > 100000;
GO

-- first non-clustered index, then Query 2 again
CREATE NONCLUSTERED INDEX IX_QuotesBig_AuthorId ON dbo.QuotesBig (AuthorId);
GO

SELECT QuoteId, AuthorId FROM dbo.QuotesBig WHERE AuthorId = 500;
GO

-- second non-clustered index, then Query3 again
CREATE NONCLUSTERED INDEX IX_QuotesBig_CreatedAt ON dbo.QuotesBig (CreatedAt);
GO

SELECT QuoteId, CreatedAt FROM dbo.QuotesBig
WHERE CreatedAt >= '2026-12-14' AND CreatedAt < '2026-12-15';
GO

-- for cost with all three indexes 
INSERT INTO dbo.QuotesBig (QuoteId, AuthorId, Text, CreatedAt) VALUES
(100001, 1, N'Test quote 1', '2026-12-15'),
(100002, 2, N'Test quote 2', '2026-12-15'),
(100003, 3, N'Test quote 3', '2026-12-15'),
(100004, 4, N'Test quote 4', '2026-12-15'),
(100005, 5, N'Test quote 5', '2026-12-15');

DELETE FROM dbo.QuotesBig WHERE QuoteId > 100000;
GO

SELECT COUNT(*) AS TotalRows FROM dbo.QuotesBig;
GO
