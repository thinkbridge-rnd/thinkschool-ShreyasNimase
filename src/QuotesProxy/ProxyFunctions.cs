using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace QuotesProxy;

// Anonymous here because linking to the Static Web App makes the platform refuse direct callers.
public sealed class ProxyFunctions(QuotesApiForwarder forwarder)
{
    [Function(nameof(ListQuotes))]
    public Task<IActionResult> ListQuotes(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "quotes")] HttpRequest request,
        CancellationToken ct) =>
        forwarder.ForwardAsync(request, "/api/quotes", UpstreamToken.ManagedIdentity, ct);

    [Function(nameof(ListMyQuotes))]
    public Task<IActionResult> ListMyQuotes(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "quotes/mine")] HttpRequest request,
        CancellationToken ct) =>
        forwarder.ForwardAsync(request, "/api/quotes/mine", UpstreamToken.SignedInUser, ct);

    [Function(nameof(GetQuote))]
    public Task<IActionResult> GetQuote(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "quotes/{id:int}")] HttpRequest request,
        int id, CancellationToken ct) =>
        forwarder.ForwardAsync(request, $"/api/quotes/{id}", UpstreamToken.ManagedIdentity, ct);

    [Function(nameof(CreateQuote))]
    public Task<IActionResult> CreateQuote(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "quotes")] HttpRequest request,
        CancellationToken ct) =>
        forwarder.ForwardAsync(request, "/api/quotes", UpstreamToken.SignedInUser, ct);

    [Function(nameof(DeleteQuote))]
    public Task<IActionResult> DeleteQuote(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "quotes/{id:int}")] HttpRequest request,
        int id, CancellationToken ct) =>
        forwarder.ForwardAsync(request, $"/api/quotes/{id}", UpstreamToken.SignedInUser, ct);

    [Function(nameof(ListCollections))]
    public Task<IActionResult> ListCollections(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "collections")] HttpRequest request,
        CancellationToken ct) =>
        forwarder.ForwardAsync(request, "/api/collections", UpstreamToken.SignedInUser, ct);

    [Function(nameof(CreateCollection))]
    public Task<IActionResult> CreateCollection(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "collections")] HttpRequest request,
        CancellationToken ct) =>
        forwarder.ForwardAsync(request, "/api/collections", UpstreamToken.SignedInUser, ct);

    [Function(nameof(GetCollection))]
    public Task<IActionResult> GetCollection(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "collections/{id:int}")] HttpRequest request,
        int id, CancellationToken ct) =>
        forwarder.ForwardAsync(request, $"/api/collections/{id}", UpstreamToken.SignedInUser, ct);

    [Function(nameof(DeleteCollection))]
    public Task<IActionResult> DeleteCollection(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "collections/{id:int}")] HttpRequest request,
        int id, CancellationToken ct) =>
        forwarder.ForwardAsync(request, $"/api/collections/{id}", UpstreamToken.SignedInUser, ct);

    [Function(nameof(AddCollectionItem))]
    public Task<IActionResult> AddCollectionItem(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "collections/{id:int}/items")] HttpRequest request,
        int id, CancellationToken ct) =>
        forwarder.ForwardAsync(request, $"/api/collections/{id}/items", UpstreamToken.SignedInUser, ct);

    [Function(nameof(RemoveCollectionItem))]
    public Task<IActionResult> RemoveCollectionItem(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "collections/{id:int}/items/{quoteId:int}")] HttpRequest request,
        int id, int quoteId, CancellationToken ct) =>
        forwarder.ForwardAsync(request, $"/api/collections/{id}/items/{quoteId}", UpstreamToken.SignedInUser, ct);

    [Function(nameof(Login))]
    public Task<IActionResult> Login(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "auth/login")] HttpRequest request,
        CancellationToken ct) =>
        forwarder.ForwardAsync(request, "/api/auth/login", UpstreamToken.None, ct);

    [Function(nameof(Refresh))]
    public Task<IActionResult> Refresh(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "auth/refresh")] HttpRequest request,
        CancellationToken ct) =>
        forwarder.ForwardAsync(request, "/api/auth/refresh", UpstreamToken.None, ct);

    [Function(nameof(Logout))]
    public Task<IActionResult> Logout(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "auth/logout")] HttpRequest request,
        CancellationToken ct) =>
        forwarder.ForwardAsync(request, "/api/auth/logout", UpstreamToken.None, ct);
}
