# Day 9 piece2: Reproduce and resolve a deadlock

Practice tables: dbo.Products (Notebook, stock 50) and dbo.Orders (order 1, Pending) in
QuotesDb. Two SSMS query windows were used as Session A (place an order) and Session B
(cancel an order). The deadlock graph was captured from the system_health Extended Events
session (xml_deadlock_report). Trace flag 1222 was also switched on for the run.

## Reproduce
| Step | Session | Statement | Result |
|---|---|---|---|
| 1 | A | BEGIN TRAN; UPDATE Products (Stock - 5) | A locks Products |
| 2 | B | BEGIN TRAN; UPDATE Orders (Cancelled) | B locks Orders |
| 3 | A | UPDATE Orders (Confirmed) | Blocked, waiting for B |
| 4 | B | UPDATE Products (Stock + 5) | Deadlock: Session A chosen as victim |

## Victim message
```
Msg 1205, Level 13, State 51, Line 13
Transaction (Process ID 71) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
```

## Deadlock graph
The full XML is in `deadlock_graph.xml`. The important parts:

| Item | Value |
|---|---|
| Victim | process159babbdc18 (spid 71), running `UPDATE dbo.Orders SET Status = N'Confirmed'` |
| Survivor | process159c76bb438 (spid 79), running `UPDATE dbo.Products SET Stock = Stock + 5` |
| Lock on dbo.Orders | owned by spid 79, wanted by spid 71 |
| Lock on dbo.Products | owned by spid 71, wanted by spid 79 |
| Isolation level | read committed |

Each process owns one table's lock and waits for the other's, which is the circular wait.

## Fix: consistent lock ordering
Both sessions now lock Products first, then Orders. Session B waits for Session A to
finish, then continues. No error 1205. Final: Stock 50, Order Cancelled.

## Why it works
With the same lock order, nobody holds one lock while waiting for another that the other
session holds, so the circular wait that causes a deadlock cannot happen.

## Scripts
- 00_setup_deadlock.sql: tables and trace flag
- 01_deadlock_session_A.sql / 01_deadlock_session_B.sql: the repro
- 02_capture_deadlock_graph.sql: reads the graph
- 03_fix_session_A.sql / 03_fix_session_B.sql: the fix
- deadlock_graph.xml: the captured graph

## What I learned
- A deadlock is a circular wait: each session holds a lock the other needs.
- SQL Server picks a victim, rolls it back with error 1205, and lets the other continue.
- Locking tables in the same order in every transaction removes the circular wait.
- The deadlock graph shows the victim, the statements, and who owns and who waits for each lock.

## What would break this
- Any transaction that locks Orders before Products can bring the deadlock back.
- Deadlocks can still happen in other ways, so the application should catch error 1205
  and retry.