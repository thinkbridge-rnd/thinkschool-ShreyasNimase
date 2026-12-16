-- (01 deadlock ) Session B
USE QuotesDb;
GO

-- STEP 2 (Session B): cancel the order, locks Orders first
BEGIN TRANSACTION;
UPDATE dbo.Orders SET Status = N'Cancelled' WHERE Id = 1;
-- switch to Session A (step 3)

-- STEP 4 (Session B): now needs Products, which Session A holds
UPDATE dbo.Products SET Stock = Stock + 5 WHERE Id = 1;

-- AFTER THE DEADLOCK
-- survived, run ROLLBACK; to release its locks.
ROLLBACK;

-- Check: should return 0
SELECT @@TRANCOUNT;
