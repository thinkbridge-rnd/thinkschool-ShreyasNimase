-- (non_repeatable_read) Session A
USE QuotesDb;
GO

SELECT *
FROM dbo.IsoDemo;

-- STEP 1
SET TRANSACTION ISOLATION LEVEL READ COMMITTED;

BEGIN TRANSACTION;

SELECT Id, Balance
FROM dbo.IsoDemo
WHERE Id = 1;
-- Result : Balance = 8000 

-- switch to Session B

-- STEP 3
SELECT Id, Balance
FROM dbo.IsoDemo
WHERE Id = 1;
-- Result : Balance = 9000 
-- same query, different answer: non-repeatable read
COMMIT;

-- reset
UPDATE dbo.IsoDemo SET Balance = 8000 WHERE Id = 1;

-----------------------------------------------
-- To prevent - use REPEATABLE READ
-- STEP 1
SET TRANSACTION ISOLATION LEVEL REPEATABLE READ;

BEGIN TRANSACTION;

SELECT Id, Balance
FROM dbo.IsoDemo
WHERE Id = 1;
-- Result: Balance = 8000
-- switch to Session B

-- STEP 3
SELECT Id, Balance
FROM dbo.IsoDemo
WHERE Id = 1;
-- Result: Balance = 8000   <- same answer both times

COMMIT;


-- Check: should return 0. If not, run ROLLBACK;
SELECT @@TRANCOUNT;
