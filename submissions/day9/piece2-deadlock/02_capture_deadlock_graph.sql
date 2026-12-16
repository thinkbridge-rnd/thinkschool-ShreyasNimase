USE QuotesDb;
GO

-- Read the deadlock details written by trace flag 1222
EXEC sp_readerrorlog 0, 1, N'Deadlock';
GO

-- If the error log shows nothing, use the built-in system_health Extended Events session
SELECT CAST(event_data AS XML) AS DeadlockGraph
FROM sys.fn_xe_file_target_read_file('system_health*.xel', NULL, NULL, NULL)
WHERE object_name = 'xml_deadlock_report';
GO
