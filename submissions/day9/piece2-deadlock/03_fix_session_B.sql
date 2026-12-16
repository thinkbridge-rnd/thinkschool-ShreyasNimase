-- (03_fix) Session B
USE QuotesDb;
GO

-- Fix: both sessions lock Products first, then Orders

-- STEP 2 : Products first as well (return the stock)
BEGIN TRANSACTION;

UPDATE dbo.Products
SET Stock = Stock + 5
WHERE Id = 1;
-- BLOCKED: just waiting for Session A, not a deadlock
-- switch to Session A (fix step 3),
-- B finishes this step by itself after A commits

--STEP 4 : then Orders, and finish
UPDATE dbo.Orders SET Status = N'Cancelled' WHERE Id = 1;
COMMIT;

SELECT * FROM dbo.Products;   -- Stock 50 (50 - 5 + 5)
SELECT * FROM dbo.Orders;     -- Status Cancelled
SELECT @@TRANCOUNT;-- 0


-- RESET
UPDATE dbo.Products SET Stock = 50 WHERE Id = 1;
UPDATE dbo.Orders   SET Status = N'Pending' WHERE Id = 1;
