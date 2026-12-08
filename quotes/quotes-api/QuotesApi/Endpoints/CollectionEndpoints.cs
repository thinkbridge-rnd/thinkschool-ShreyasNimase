using QuotesApi.Models;
using QuotesApi.Repositories;
using QuotesApi.Time;

namespace QuotesApi.Endpoints;

public record CreateCollectionRequest(string? Name, string? OwnerId);
public record AddItemRequest(int QuoteId);

public static class CollectionEndpoints
{
    public static IEndpointRouteBuilder MapCollectionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/collections");

        group.MapPost("/", async (CreateCollectionRequest request, ICollectionRepository repo, CancellationToken ct) =>
        {
            var collection = new Collection(request.Name, request.OwnerId);
            await repo.AddAsync(collection, ct);
            return Results.Created($"/api/collections/{collection.Id}", collection);
        });

        group.MapPost("/{id:int}/items", async (int id, AddItemRequest request,
            ICollectionRepository repo, IQuoteRepository quotes, IClock clock, CancellationToken ct) =>
        {
            var collection = await repo.GetByIdAsync(id, ct);
            if (collection is null) return Results.NotFound();
            if (await quotes.GetByIdAsync(request.QuoteId, ct) is null) return Results.NotFound();

            collection.AddItem(request.QuoteId, clock.UtcNow);
            await repo.UpdateAsync(collection, ct);
            return Results.Ok(collection);
        });

        group.MapDelete("/{id:int}/items/{quoteId:int}", async (int id, int quoteId,
            ICollectionRepository repo, CancellationToken ct) =>
        {
            var collection = await repo.GetByIdAsync(id, ct);
            if (collection is null) return Results.NotFound();
            collection.RemoveItem(quoteId);

            await repo.UpdateAsync(collection, ct);
            return Results.NoContent();
        });

        return app;
    }
}