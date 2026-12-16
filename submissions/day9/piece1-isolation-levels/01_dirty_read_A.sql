-- (Dirty Read) Session A
USE QuotesDb;
GO

SELECT *
FROM dbo.IsoDemo;

-- STEP 1 
BEGIN TRANSACTION;
UPDATE dbo.IsoDemo
SET Balance = 5000
WHERE Id = 1;

SELECT *
FROM dbo.IsoDemo
WHERE Id = 1;
-- Result: Balance = 5000

-- do not Commit or Rollback , switch to Session B

-- STEP 3
ROLLBACK;

-- switch to Session B

----------------------------------------------------------------------
-- To prevent dirty reads, use a higher isolation level such as READ COMMITTED

-- STEP 1
BEGIN TRANSACTION;

UPDATE dbo.IsoDemo
SET Balance = 3000
WHERE Id = 1;

-- Keep transaction open, switch to Session B

-- STEP 3
ROLLBACK;

-- Check :should return 0. If not, run ROLLBACK;
-------------------------------------------------------------
SELECT @@TRANCOUNT;
