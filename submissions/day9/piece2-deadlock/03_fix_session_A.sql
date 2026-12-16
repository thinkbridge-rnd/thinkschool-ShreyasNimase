-- (03_fix) Session A
USE QuotesDb;
GO

-- Fix: both sessions lock
-- Products first, then Orders

-- STEP 1 : Products first
BEGIN TRANSACTION;

UPDATE dbo.Products
SET Stock = Stock - 5
WHERE Id = 1;
-- switch to Session B (fix step 2)

-- STEP 3 (Session A): then Orders, and finish
UPDATE dbo.Orders SET Status = N'Confirmed' WHERE Id = 1;
COMMIT;
-- Session B's step 2 now completes by itself.
-- Switch to Session B (fix step 4)
