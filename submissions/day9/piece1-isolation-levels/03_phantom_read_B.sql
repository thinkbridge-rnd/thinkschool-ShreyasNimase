-- (phantom read) Session B
USE QuotesDb;
GO

-- STEP 2
INSERT INTO dbo.IsoDemo (Id, Name, Balance)
VALUES (4, N'Sanket', 2000);
-- switch to Session A

-------------------------------------------------------------
-- to prevent uses SERIALIZABLE

-- STEP 2
INSERT INTO dbo.IsoDemo (Id, Name, Balance)
VALUES (4, N'Sanket', 2000);
-- BLOCKED: the range 1 to 10 is locked, so no new rows can be added to it
-- switch to Session A

-- now insert finishes by itself (Sanket is inserted after Session A commits)

-- STEP 4 - after commit in Session A
SELECT Id, Name, Balance FROM dbo.IsoDemo WHERE Id BETWEEN 1 AND 10;
-- Result :  rows (Shreyas, Rohan, Kiran, Sanket)

-- RESET 
DELETE FROM dbo.IsoDemo WHERE Id = 4;
SELECT * FROM dbo.IsoDemo;   -- back to 3 rows:

-- Check should return 0. If not, run ROLLBACK;
SELECT @@TRANCOUNT;
