# Day 10 piece2: Query translation and projections

Small console project (ProjectionDemo, .NET 10, EF Core 10) that reads dbo.QuotesBig
(100,000 rows). SQL is logged with LogTo (CommandExecuted events) and
EnableSensitiveDataLogging, which is for development only.

## 1. Original query (whole entities)
```csharp
var quotes = ctx.Quotes.Where(q => q.AuthorId == 500).ToList();
```
```sql
SELECT [q].[QuoteId], [q].[AuthorId], [q].[CreatedAt], [q].[Text]
FROM [QuotesBig] AS [q]
WHERE [q].[AuthorId] = 500
```
Rows returned: 100

## 2. Projected query (only needed columns)
```csharp
var quotes = ctx.Quotes.Where(q => q.AuthorId == 500)
    .Select(q => new QuoteDto { QuoteId = q.QuoteId, Text = q.Text }).ToList();
```
```sql
SELECT [q].[QuoteId], [q].[Text]
FROM [QuotesBig] AS [q]
WHERE [q].[AuthorId] = 500
```
It fetches 2 columns instead of 4. On a wider table the saving would be bigger.

## 3. Client-side evaluation caught and fixed
Bad: ToList() before Where, so SQL has no WHERE and returns every row.
```csharp
var all = ctx.Quotes.ToList();
var filtered = all.Where(q => q.AuthorId == 500).ToList();
```
```sql
SELECT [q].[QuoteId], [q].[AuthorId], [q].[CreatedAt], [q].[Text]
FROM [QuotesBig] AS [q]
```
Result: 100,000 rows fetched to keep 100, 1166 ms.

Fixed: filter before ToList so SQL does the filtering.
```csharp
var filtered = ctx.Quotes.Where(q => q.AuthorId == 500).ToList();
```
```sql
SELECT [q].[QuoteId], [q].[AuthorId], [q].[CreatedAt], [q].[Text]
FROM [QuotesBig] AS [q]
WHERE [q].[AuthorId] = 500
```
Result: 100 rows fetched, 13 ms (about 90x faster).

Also tested: a custom C# method inside Where (Helpers.IsAuthor500) makes EF throw
"The LINQ expression ... could not be translated".

![console output](console_output.png)

## What I learned
- Logging shows the exact SQL EF sends to the database.
- A projection with Select fetches only the columns I need.
- ToList() before Where silently moves the filtering into C#, so SQL Server sends every row.

## What would break this
- A custom C# method in Where cannot be translated to SQL, so EF throws.
- A DTO from a projection is not tracked, so it cannot be saved.
- Sensitive data logging must not be used in production.

## Files
- ProjectionDemo/Program.cs: the demo
- ProjectionDemo/QuotesContext.cs: entity, DTO, Helpers and DbContext with logging
- console_output.png, console_output.txt: the run