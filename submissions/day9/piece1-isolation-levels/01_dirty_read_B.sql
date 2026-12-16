-- (Dirty read) Session B
USE QuotesDb;
GO

-- STEP 2
SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;

SELECT Id, Balance
FROM dbo.IsoDemo
WHERE Id = 1;
-- Result : Balance = 5000
-- switch to Session A

-- STEP 4
SELECT Id, Balance
FROM dbo.IsoDemo
WHERE Id = 1;
-- Result: Balance = 8000

-----------------------------------------------------------------------
-- To prevent dirty reads, use a higher isolation level such as READ COMMITTED

-- STEP 2

SET TRANSACTION ISOLATION LEVEL READ COMMITTED;

SELECT Id, Balance
FROM dbo.IsoDemo
WHERE Id = 1;
-- Session A exclusive lock, can't read uncommited changes under READ COMMITTED
-- dirty read prevented
-- switch to Session A

-- STEP 4
SELECT Id, Balance
FROM dbo.IsoDemo
WHERE Id = 1;
-- Result: Balance = 8000
-- get only committed data


-- Check in both windows: should return 0. If not, run ROLLBACK;
-------------------------------------------------------------
SELECT @@TRANCOUNT;