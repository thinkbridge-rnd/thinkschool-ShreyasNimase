using System.Globalization;
using System.Security.Claims;
using QuotesApi.Auth;
using QuotesApi.Dtos;
using QuotesApi.Messaging;
using QuotesApi.Models;
using QuotesApi.Repositories;
using QuotesApi.Time;

namespace QuotesApi.Endpoints;

public static class QuoteEndpoints
{
    public static IEndpointRouteBuilder MapQuoteEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/quotes");

        group.MapGet("/", async (IQuoteRepository repo, HttpResponse response, CancellationToken ct,
            string? search = null, int page = 1, int size = 10) =>
        {
            search = search?.Trim();
            var errors = new Dictionary<string, string[]>();
            if (page < 1) errors["page"] = ["page must be 1 or greater."];
            if (size < 1 || size > 100) errors["size"] = ["size must be between 1 and 100."];
            if (search?.Length > 100) errors["search"] = ["search must be 100 characters or fewer."];
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            var (quotes, total) = await repo.GetPageAsync(search, page, size, ct);
            response.Headers["X-Total-Count"] = total.ToString(CultureInfo.InvariantCulture);
            return Results.Ok(quotes.Select(QuoteResponse.From));
        }).AllowAnonymous();

        group.MapGet("/{id:int}", async (int id, IQuoteRepository repo, CancellationToken ct) =>
        {
            var quote = await repo.GetByIdAsync(id, ct);
            return quote is null ? Results.NotFound() : Results.Ok(QuoteResponse.From(quote));
        }).AllowAnonymous();

        group.MapPost("/", async (CreateQuoteRequest request, IQuoteRepository repo,
            IClock clock, ClaimsPrincipal user, CancellationToken ct) =>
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
            return Results.Created($"/api/quotes/{quote.Id}", QuoteResponse.From(quote));
        }).RequireAuthorization(Policies.CanWriteQuotes);

        group.MapDelete("/{id:int}", async (int id, IQuoteRepository repo, IQuoteDeletedPublisher publisher,
            CancellationToken ct) =>
        {
            var deleted = await repo.DeleteAsync(id, ct);
            if (!deleted) return Results.NotFound();

            // Not ct: the quote is already deleted, so a client disconnect must not drop the event.
            await publisher.PublishAsync(id, CancellationToken.None);

            return Results.NoContent();
        }).RequireAuthorization(Policies.CanDeleteOwnQuote);

        return app;
    }
}
