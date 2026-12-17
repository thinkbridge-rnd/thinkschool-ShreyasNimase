using System.Diagnostics;
using Microsoft.EntityFrameworkCore;

const string ConnectionString =
    "Server=localhost;Database=QuotesDb;Trusted_Connection=True;TrustServerCertificate=True;";

// ---------------------------------------------------------------
// 1. ORIGINAL: pulls whole entities (every column)
// ---------------------------------------------------------------
Console.WriteLine("=== 1. ORIGINAL: whole entities ===");
using (var ctx = new QuotesContext(ConnectionString))
{
    var quotes = ctx.Quotes
        .Where(q => q.AuthorId == 500)
        .ToList();
    Console.WriteLine($"Rows returned: {quotes.Count}");
}

// ---------------------------------------------------------------
// 2. PROJECTED: only the columns we need
// ---------------------------------------------------------------
Console.WriteLine();
Console.WriteLine("=== 2. PROJECTED: only QuoteId and Text ===");
using (var ctx = new QuotesContext(ConnectionString))
{
    var quotes = ctx.Quotes
        .Where(q => q.AuthorId == 500)
        .Select(q => new QuoteDto { QuoteId = q.QuoteId, Text = q.Text })
        .ToList();
    Console.WriteLine($"Rows returned: {quotes.Count}");
}

// ---------------------------------------------------------------
// 3A. EF refuses a method it cannot turn into SQL
// ---------------------------------------------------------------
Console.WriteLine();
Console.WriteLine("=== 3A. Custom C# method inside Where ===");
using (var ctx = new QuotesContext(ConnectionString))
{
    try
    {
        var quotes = ctx.Quotes
            .Where(q => Helpers.IsAuthor500(q))
            .ToList();
        Console.WriteLine($"Rows returned: {quotes.Count}");
    }
    catch (InvalidOperationException ex)
    {
        var message = ex.Message;
        Console.WriteLine("EF refused: " + (message.Length > 250 ? message[..250] + "..." : message));
    }
}

// ---------------------------------------------------------------
// 3B. ACCIDENTAL CLIENT-SIDE EVALUATION: ToList() too early
// ---------------------------------------------------------------
Console.WriteLine();
Console.WriteLine("=== 3B. BAD: ToList() before Where ===");
using (var ctx = new QuotesContext(ConnectionString))
{
    var sw = Stopwatch.StartNew();
    var all = ctx.Quotes.ToList();                       // SQL has NO WHERE: every row comes back
    var filtered = all.Where(q => q.AuthorId == 500).ToList();   // filtering happens in C#
    sw.Stop();
    Console.WriteLine($"Rows fetched from SQL: {all.Count}, rows kept: {filtered.Count}, time: {sw.ElapsedMilliseconds} ms");
}

// ---------------------------------------------------------------
// 4. FIXED: Where before ToList, so SQL does the filtering
// ---------------------------------------------------------------
Console.WriteLine();
Console.WriteLine("=== 4. FIXED: Where before ToList ===");
using (var ctx = new QuotesContext(ConnectionString))
{
    var sw = Stopwatch.StartNew();
    var filtered = ctx.Quotes
        .Where(q => q.AuthorId == 500)
        .ToList();
    sw.Stop();
    Console.WriteLine($"Rows fetched from SQL: {filtered.Count}, time: {sw.ElapsedMilliseconds} ms");
}
