-- (phantom read) Session A
USE QuotesDb;
GO

-- STEP 1
SET TRANSACTION ISOLATION LEVEL REPEATABLE READ;

BEGIN TRANSACTION;

SELECT Id, Name, Balance
FROM dbo.IsoDemo
WHERE Id BETWEEN 1 AND 10;
-- Result : 3 rows (Shreyas, Rohan, Kiran)
-- switch to Session B

-- STEP 3
SELECT Id, Name,Balance
FROM dbo.IsoDemo
WHERE Id BETWEEN 1 AND 10;
-- Result :  rows (Shreyas, Rohan, Kiran, Sanket) <- phantom read

COMMIT;

-- RESET
DELETE FROM dbo.IsoDemo WHERE Id = 4;

-------------------------------------------------------------
-- to prevent uses SERIALIZABLE

-- STEP 1
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;

BEGIN TRANSACTION;

SELECT Id, Name, Balance
FROM dbo.IsoDemo
WHERE Id BETWEEN 1 AND 10;
-- Result : 3 rows (Shreyas, Rohan, Kiran)
-- switch to Session B

-- STEP 3
SELECT Id, Name, Balance
FROM dbo.IsoDemo
WHERE Id BETWEEN 1 AND 10;
-- Result: 3 rows   <- no phantom
COMMIT;

-- switch to Session B


-- Check in both windows: should return 0. If not, run ROLLBACK;
SELECT @@TRANCOUNT;
