using System.Security.Claims;
using QuotesApi.Auth;
using QuotesApi.Dtos;
using QuotesApi.Models;
using QuotesApi.Repositories;
using QuotesApi.Time;

namespace QuotesApi.Endpoints;

// No OwnerId: the owner is whoever the token says the caller is.
public record CreateCollectionRequest(string? Name);
public record AddItemRequest(int QuoteId);

public static class CollectionEndpoints
{
    public static IEndpointRouteBuilder MapCollectionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/collections");

        group.MapPost("/", async (CreateCollectionRequest request, ICollectionRepository repo,
            ClaimsPrincipal user, CancellationToken ct) =>
        {
            // The owner comes from the signed token, never from the request body (that could be faked).
            var collection = new Collection(request.Name, user.UserId);
            await repo.AddAsync(collection, ct);
            return Results.Created($"/api/collections/{collection.Id}", collection);
        }).RequireAuthorization(Policies.CanWriteQuotes);   // token must grant quotes.write

        group.MapGet("/{id:int}", async (int id, ICollectionRepository repo, IQuoteRepository quotes,
            CancellationToken ct) =>
        {
            var collection = await repo.GetByIdAsync(id, ct);
            if (collection is null) return Results.NotFound();

            var items = collection.Items.OrderBy(i => i.AddedAt).ToList();   // the database returns items in no fixed order
            var byId = (await quotes.GetByIdsAsync(items.Select(i => i.QuoteId).ToList(), ct))
                .ToDictionary(q => q.Id);

            var result = items
                .Where(i => byId.ContainsKey(i.QuoteId))   // missing = soft-deleted after it was added
                .Select(i => QuoteResponse.From(byId[i.QuoteId]))
                .ToList();

            return Results.Ok(new CollectionResponse(collection.Id, collection.Name, result));
        }).RequireAuthorization(Policies.CanReadOwnCollection);

        group.MapPost("/{id:int}/items", async (int id, AddItemRequest request,
            ICollectionRepository repo, IQuoteRepository quotes, IClock clock, CancellationToken ct) =>
        {
            var collection = await repo.GetByIdAsync(id, ct);
            if (collection is null) return Results.NotFound();
            if (await quotes.GetByIdAsync(request.QuoteId, ct) is null) return Results.NotFound();

            collection.AddItem(request.QuoteId, clock.UtcNow);
            await repo.UpdateAsync(collection, ct);
            return Results.Ok(collection);
        }).RequireAuthorization(Policies.CanEditOwnCollection);   // write scope + owner only

        group.MapDelete("/{id:int}/items/{quoteId:int}", async (int id, int quoteId,
            ICollectionRepository repo, CancellationToken ct) =>
        {
            var collection = await repo.GetByIdAsync(id, ct);
            if (collection is null) return Results.NotFound();
            collection.RemoveItem(quoteId);

            await repo.UpdateAsync(collection, ct);
            return Results.NoContent();
        }).RequireAuthorization(Policies.CanEditOwnCollection);   // write scope + owner only

        return app;
    }
}