-- (01 deadlock ) Session A
USE QuotesDb;
GO

-- STEP 1 : place an order, locks Product first
BEGIN TRANSACTION;
UPDATE dbo.Products SET Stock = Stock - 5 WHERE Id = 1;

select * from dbo.Products ;
-- switch to Session B (step 2)

-- STEP 3 (Session A): now needs Orders, which Session B holds
UPDATE dbo.Orders SET Status = N'Confirmed' WHERE Id = 1;
-- BLOCKED:"Executing query..."  spinner on
-- switch to Session B (step 4)

-- AFTER THE DEADLOCK
-- Msg 1205, its transaction is already rolled back.

-- Check: should return 0
SELECT @@TRANCOUNT;


-- RESET
UPDATE dbo.Products SET Stock = 50 WHERE Id = 1;
UPDATE dbo.Orders   SET Status = N'Pending' WHERE Id = 1;
