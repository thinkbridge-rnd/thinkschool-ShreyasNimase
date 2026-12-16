-- (non_repeatable_read) Session B
USE QuotesDb;
GO

-- STEP 2
UPDATE dbo.IsoDemo
SET Balance = 9000
WHERE Id = 1;

-- switch to Session A

--------------------------------------------
-- To prevent - use REPEATABLE READ

-- STEP 2
UPDATE dbo.IsoDemo
SET Balance = 9000
WHERE Id = 1;
-- BLOCKED - Session A holds lock on row it read
-- switch to Session A

-- after commit in Session A
SELECT Id, Balance
FROM dbo.IsoDemo
WHERE Id = 1;
-- Result: Balance = 9000

-- reset
UPDATE dbo.IsoDemo SET Balance = 8000 WHERE Id = 1;

-- Check: should return 0. If not, run ROLLBACK;
SELECT @@TRANCOUNT;
