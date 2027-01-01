using System.Globalization;
using System.Security.Claims;
using QuotesApi.Auth;
using QuotesApi.Caching;
using QuotesApi.Dtos;
using QuotesApi.Models;
using QuotesApi.Repositories;
using QuotesApi.Time;

namespace QuotesApi.Endpoints;

public static class QuoteEndpoints
{
    public static IEndpointRouteBuilder MapQuoteEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/quotes");

        group.MapGet("/", async (IQuoteRepository repo, QuoteListCache cache, HttpResponse response,
            CancellationToken ct, string? search = null, int page = 1, int size = 10) =>
        {
            search = search?.Trim();
            var errors = ValidateList(search, page, size);
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            // Search and deep pages are anonymous input, so they are not cached.
            if (string.IsNullOrEmpty(search) && page <= 10)
            {
                var cached = await cache.GetPageAsync(page, size);
                response.Headers["X-Total-Count"] = cached.Total.ToString(CultureInfo.InvariantCulture);
                return Results.Ok(cached.Items);
            }

            var (quotes, total) = await repo.GetPageAsync(search, page, size, ct);
            response.Headers["X-Total-Count"] = total.ToString(CultureInfo.InvariantCulture);
            return Results.Ok(quotes.Select(QuoteResponse.From));
        }).AllowAnonymous();

        // Not cached: the list cache is shared by every caller.
        group.MapGet("/mine", async (IQuoteRepository repo, ClaimsPrincipal user, HttpResponse response,
            CancellationToken ct, string? search = null, int page = 1, int size = 10) =>
        {
            if (user.UserId is not { } ownerId) return Results.Forbid();

            search = search?.Trim();
            var errors = ValidateList(search, page, size);
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            var (quotes, total) = await repo.GetPageByOwnerAsync(ownerId, search, page, size, ct);
            response.Headers["X-Total-Count"] = total.ToString(CultureInfo.InvariantCulture);
            return Results.Ok(quotes.Select(QuoteResponse.From));
        }).RequireAuthorization();

        group.MapGet("/{id:int}", async (int id, IQuoteRepository repo, CancellationToken ct) =>
        {
            var quote = await repo.GetByIdAsync(id, ct);
            return quote is null ? Results.NotFound() : Results.Ok(QuoteDetailResponse.From(quote));
        }).AllowAnonymous();

        group.MapPost("/", async (CreateQuoteRequest request, IQuoteRepository repo,
            IClock clock, ClaimsPrincipal user, QuoteListCache cache, CancellationToken ct) =>
        {
            // Owner comes from the signed token, never the request body.
            var result = Quote.Create(request.Author, request.Text, clock.UtcNow.UtcDateTime, user.UserId);
            if (result.Error is not null)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    [result.Field!] = [result.Error]   // Field is always set when Error is set
                });
            }

            var quote = await repo.AddAsync(result.Quote!, ct);
            // The change is saved, so a client disconnect must not skip this.
            await cache.InvalidateAsync(CancellationToken.None);
            return Results.Created($"/api/quotes/{quote.Id}", QuoteResponse.From(quote));
        }).RequireAuthorization(Policies.CanWriteQuotes);

        group.MapDelete("/{id:int}", async (int id, IQuoteRepository repo, QuoteListCache cache, CancellationToken ct) =>
        {
            var deleted = await repo.DeleteAsync(id, ct);
            if (!deleted) return Results.NotFound();

            // The change is saved, so a client disconnect must not skip this.
            await cache.InvalidateAsync(CancellationToken.None);
            return Results.NoContent();
        }).RequireAuthorization(Policies.CanDeleteOwnQuote);

        return app;
    }

    private static Dictionary<string, string[]> ValidateList(string? search, int page, int size)
    {
        var errors = new Dictionary<string, string[]>();
        if (page < 1) errors["page"] = ["page must be 1 or greater."];
        if (size < 1 || size > 100) errors["size"] = ["size must be between 1 and 100."];
        if (search?.Length > 100) errors["search"] = ["search must be 100 characters or fewer."];
        return errors;
    }
}
