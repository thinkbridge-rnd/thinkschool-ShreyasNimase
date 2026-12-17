using System.Diagnostics;
using Microsoft.EntityFrameworkCore;

const string ConnectionString =
    "Server=localhost;Database=QuotesDb;Trusted_Connection=True;TrustServerCertificate=True;";

// If you use SQL Express, change Server to localhost\SQLEXPRESS

// ---------------------------------------------------------------
// PART 1: identity resolution (tracked vs not tracked)
// ---------------------------------------------------------------
Console.WriteLine("=== PART 1: identity resolution ===");

using (var ctx = new QuotesContext(ConnectionString))
{
    var first = ctx.Quotes.First(q => q.QuoteId == 1);
    var second = ctx.Quotes.First(q => q.QuoteId == 1);
    Console.WriteLine($"TRACKED: same object? {ReferenceEquals(first, second)}");
    Console.WriteLine($"TRACKED: entities in change tracker: {ctx.ChangeTracker.Entries().Count()}");
}

using (var ctx = new QuotesContext(ConnectionString))
{
    var first = ctx.Quotes.AsNoTracking().First(q => q.QuoteId == 1);
    var second = ctx.Quotes.AsNoTracking().First(q => q.QuoteId == 1);
    Console.WriteLine($"NO TRACKING: same object? {ReferenceEquals(first, second)}");
    Console.WriteLine($"NO TRACKING: entities in change tracker: {ctx.ChangeTracker.Entries().Count()}");
}


// ---------------------------------------------------------------
// PART 2: entity states (SaveChanges is never called, so the database is not changed)
// ---------------------------------------------------------------
Console.WriteLine();
Console.WriteLine("=== PART 2: entity states ===");

using (var ctx = new QuotesContext(ConnectionString))
{
    var quote = ctx.Quotes.First(q => q.QuoteId == 1);
    Console.WriteLine($"TRACKED, just loaded:  {ctx.Entry(quote).State}");

    quote.Text = "Changed in memory only";
    Console.WriteLine($"TRACKED, after editing: {ctx.Entry(quote).State}");
}

using (var ctx = new QuotesContext(ConnectionString))
{
    var quote = ctx.Quotes.AsNoTracking().First(q => q.QuoteId == 1);
    quote.Text = "Changed in memory only";
    Console.WriteLine($"NO TRACKING, after editing: {ctx.Entry(quote).State}");
}


// ---------------------------------------------------------------
// PART 3: read 10,000 rows with and without tracking
// ---------------------------------------------------------------
Console.WriteLine();
Console.WriteLine("=== PART 3: 10,000-row read ===");

// Warm-up: the first run is slow because EF builds its model, so these results are ignored
Measure(ReadTracked);
Measure(ReadNoTracking);

const int Runs = 5;
var trackedTimes = new List<double>();
var trackedBytes = new List<long>();
var noTrackTimes = new List<double>();
var noTrackBytes = new List<long>();

for (int i = 0; i < Runs; i++)
{
    var t = Measure(ReadTracked);
    trackedTimes.Add(t.Ms);
    trackedBytes.Add(t.Bytes);

    var n = Measure(ReadNoTracking);
    noTrackTimes.Add(n.Ms);
    noTrackBytes.Add(n.Bytes);
}

Console.WriteLine("Run | Tracked ms | Tracked KB | NoTracking ms | NoTracking KB");
for (int i = 0; i < Runs; i++)
{
    Console.WriteLine($"{i + 1,3} | {trackedTimes[i],10:F1} | {trackedBytes[i] / 1024,10:N0} | {noTrackTimes[i],13:F1} | {noTrackBytes[i] / 1024,13:N0}");
}
Console.WriteLine($"AVG | {trackedTimes.Average(),10:F1} | {trackedBytes.Average() / 1024,10:N0} | {noTrackTimes.Average(),13:F1} | {noTrackBytes.Average() / 1024,13:N0}");

// ---------------------------------------------------------------
// The two query variants
// ---------------------------------------------------------------

static int ReadTracked(QuotesContext ctx)
{
    var list = ctx.Quotes
        .OrderBy(q => q.QuoteId)
        .Take(10000)
        .ToList();
    return list.Count;
}

static int ReadNoTracking(QuotesContext ctx)
{
    var list = ctx.Quotes
        .AsNoTracking()
        .OrderBy(q => q.QuoteId)
        .Take(10000)
        .ToList();
    return list.Count;
}

// Runs one read with a fresh DbContext and measures time and memory allocated
static (double Ms, long Bytes) Measure(Func<QuotesContext, int> read)
{
    GC.Collect();
    GC.WaitForPendingFinalizers();
    GC.Collect();

    long before = GC.GetTotalAllocatedBytes(true);
    var sw = Stopwatch.StartNew();

    using var ctx = new QuotesContext(
        "Server=localhost;Database=QuotesDb;Trusted_Connection=True;TrustServerCertificate=True;");
    int count = read(ctx);

    sw.Stop();
    long after = GC.GetTotalAllocatedBytes(true);

    if (count != 10000) throw new Exception($"Expected 10000 rows but got {count}");
    return (sw.Elapsed.TotalMilliseconds, after - before);
}