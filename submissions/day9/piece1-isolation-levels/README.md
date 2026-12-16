# Day 9 piece1: Isolation levels and read anomalies

Practice table: dbo.IsoDemo in QuotesDb with 3 rows (Shreyas 8000, Rohan 4000, Kiran 6000).
Two SSMS query windows were used as Session A and Session B, with one script file per
session for each anomaly.

**Note:** READ COMMITTED is the default isolation level in SQL Server, so any session that
does not set a level behaves this way. This is why a dirty read does not happen unless a
session explicitly sets READ UNCOMMITTED.

## Anomaly -> lowest isolation level that prevents it

| Anomaly | Reproduced at | Lowest level that prevents it | How it is prevented |
|---|---|---|---|
| Dirty read | READ UNCOMMITTED | READ COMMITTED | Reader waits until the other session commits or rolls back |
| Non-repeatable read | READ COMMITTED | REPEATABLE READ | The row that was read stays locked until the transaction ends |
| Phantom read | REPEATABLE READ | SERIALIZABLE | The range that was read is locked, so no rows can be inserted into it |

All four levels:

| Isolation level | Dirty read | Non-repeatable read | Phantom read |
|---|---|---|---|
| READ UNCOMMITTED | Possible | Possible | Possible |
| READ COMMITTED (default) | Prevented | Possible | Possible |
| REPEATABLE READ | Prevented | Prevented | Possible |
| SERIALIZABLE | Prevented | Prevented | Prevented |

## Scripts
- Setup: creates and fills dbo.IsoDemo
- Dirty read: Session A and Session B files
- Non-repeatable read: Session A and Session B files
- Phantom read: Session A and Session B files

Each file has the steps numbered in the order they must be run, and says when to switch
to the other session.

## What I observed

**1. Dirty read**
- Session A updated Shreyas's balance to 5000 without committing.
- Session B with READ UNCOMMITTED read 5000. After Session A rolled back, Session B read
  8000, so it had seen data that never existed.
- With READ COMMITTED, Session B's SELECT waited until Session A rolled back, then
  returned 8000.

**2. Non-repeatable read**
- Session A (READ COMMITTED) read the balance as 8000. Session B updated it to 9000 and
  committed. Session A read the same row again and got 9000.
- With REPEATABLE READ, Session B's UPDATE waited until Session A committed, and Session A
  read 8000 both times.

**3. Phantom read**
- Session A (REPEATABLE READ) read Id 1 to 10 and got 3 rows. Session B inserted Sanket
  (Id 4). Session A ran the same query again and got 4 rows.
- With SERIALIZABLE, Session B's INSERT waited until Session A committed, and Session A
  got 3 rows both times.

## What I learned
- READ COMMITTED is the default level. It stops dirty reads, but not non-repeatable reads
  or phantom reads.
- Each higher level blocks one more anomaly: REPEATABLE READ stops non-repeatable reads
  and SERIALIZABLE stops phantom reads.
- They work with locks, so the other session has to wait. That waiting is the cost of
  higher isolation.
- REPEATABLE READ locks the rows it read, but not the gaps between them, which is why a
  new row can still appear.

## What would break this
- If a transaction is left open with no COMMIT or ROLLBACK, its locks keep other sessions
  waiting.
- Higher isolation levels hold locks longer, so under load they cause more blocking and
  can lead to deadlocks.
- If the database had READ_COMMITTED_SNAPSHOT turned on, READ COMMITTED would use row
  versions instead of locks, and the blocked steps would not block.